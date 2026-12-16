// Features/Payments/StripeWebhookFlowTests.cs
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;

namespace dotnet_campus_canteen.Tests.Features.Payments;

/// <summary>
/// Exercises the real webhook endpoint wiring (raw-body read -> signature verification ->
/// ConfirmPaymentCommand) WITHOUT any outbound Stripe call: the provider stays Fake, we only
/// set a webhook secret and POST a locally-signed Stripe event. This proves a signed event
/// drives an AwaitingPayment card order to Placed through the same path Stripe would use.
/// </summary>
public class StripeWebhookFlowTests : IAsyncLifetime
{
    private const string WebhookSecret = "whsec_integration_test_secret";

    private sealed class WebhookFactory : CanteenWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Set the webhook secret BEFORE the base host builds, keeping Payments:Provider = Fake.
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Payments:Stripe:WebhookSecret"] = WebhookSecret,
                });
            });

            base.ConfigureWebHost(builder);
        }
    }

    private WebhookFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _factory = new WebhookFactory();
        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Given_SignedSucceededEvent_When_PostedToWebhook_Then_OrderBecomesPlaced()
    {
        // Arrange: a card order left AwaitingPayment, with a Pending payment + provider reference.
        var (studentId, menuItemId) = await SeedAsync();
        var createResponse = await _client.PostAsJsonAsync("/api/v1/orders", OrderRequest(studentId, menuItemId));
        var order = await createResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();
        order!.Status.Should().Be(OrderStatus.AwaitingPayment);
        order.PaymentReference.Should().NotBeNullOrEmpty();

        // A Stripe payment_intent.succeeded event whose id matches the stored reference and
        // whose metadata carries the order id (as the real provider would set it).
        var body = SucceededEventJson(order.PaymentReference!, order.Id);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/stripe/webhook")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Stripe-Signature", Sign(body, WebhookSecret));

        // Act
        var response = await _client.SendAsync(request);

        // Assert HTTP + DB state.
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        var persistedOrder = await db.Orders.FindAsync(order.Id);
        persistedOrder!.Status.Should().Be(OrderStatus.Placed);
        var payment = await db.Payments.FirstOrDefaultAsync(p => p.OrderId == order.Id);
        payment!.Status.Should().Be(PaymentStatus.Succeeded);
    }

    [Fact]
    public async Task Given_ForgedSignature_When_PostedToWebhook_Then_Returns400AndOrderUnchanged()
    {
        var (studentId, menuItemId) = await SeedAsync();
        var createResponse = await _client.PostAsJsonAsync("/api/v1/orders", OrderRequest(studentId, menuItemId));
        var order = await createResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();

        var body = SucceededEventJson(order!.PaymentReference!, order.Id);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/stripe/webhook")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        // Signed with a different secret -> forged.
        request.Headers.Add("Stripe-Signature", Sign(body, "whsec_wrong"));

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        var persistedOrder = await db.Orders.FindAsync(order.Id);
        persistedOrder!.Status.Should().Be(OrderStatus.AwaitingPayment);
    }

    private async Task<(Guid studentId, Guid menuItemId)> SeedAsync()
    {
        var studentResponse = await _client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Hook", LastName = "Tester", PhoneNumber = "0700000009" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await _client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Bun Item", Price = 5.00m, Currency = Currency.RON, Ingredients = new[] { Ingredient.Bun } });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        using var scope = _factory.Services.CreateScope();
        var stockRepo = scope.ServiceProvider.GetRequiredService<IStockRepository>();
        await stockRepo.SetStockAsync(Ingredient.Bun, 50);

        return (student!.Id, item!.Id);
    }

    private static object OrderRequest(Guid studentId, Guid menuItemId)
    {
        var start = DateTime.UtcNow.AddHours(1);
        return new
        {
            StudentId = studentId,
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } },
            PaymentMethod = PaymentMethod.Card,
        };
    }

    private static string SucceededEventJson(string paymentIntentId, Guid orderId) => $$"""
    {
      "id": "evt_{{Guid.NewGuid():N}}",
      "object": "event",
      "type": "payment_intent.succeeded",
      "data": {
        "object": {
          "id": "{{paymentIntentId}}",
          "object": "payment_intent",
          "metadata": { "orderId": "{{orderId}}" }
        }
      }
    }
    """;

    private static string Sign(string payload, string secret)
    {
        var t = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{t}.{payload}"));
        return $"t={t.ToString(CultureInfo.InvariantCulture)},v1={Convert.ToHexStringLower(hash)}";
    }
}
