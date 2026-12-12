using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;
using dotnet_campus_canteen.Features.Kitchen.GetKitchenFeedback;
using dotnet_campus_canteen.Features.Me.SubmitOrderFeedback;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Me;

public class OrderFeedbackTests : MeTestBase
{
    private HttpClient KitchenAfter10(string userId)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow.Date.AddHours(11));
        var client = Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            var descriptors = s.Where(d => d.ServiceType == typeof(TimeProvider)).ToList();
            foreach (var d in descriptors)
                s.Remove(d);
            s.AddSingleton<TimeProvider>(clock);
        })).CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, KeycloakRealmRoles.KitchenStaff);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);
        return client;
    }

    private async Task<Guid> MarkPickedUpAsync(HttpClient kitchen, HttpClient kitchenAfter10, Guid orderId)
    {
        var confirmRes = await kitchen.PostAsync($"/api/v2/kitchen/orders/{orderId}/confirm", null);
        confirmRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var readyRes = await kitchen.PostAsync($"/api/v2/kitchen/orders/{orderId}/ready", null);
        readyRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var pickedUpRes = await kitchenAfter10.PostAsync($"/api/v2/kitchen/orders/{orderId}/picked-up", null);
        pickedUpRes.StatusCode.Should().Be(HttpStatusCode.OK);

        return orderId;
    }

    [Fact]
    public async Task Given_PickedUpOrder_When_StudentSubmitsFeedback_Then_Returns201AndUpdatesOrdersMenuRatingsAndKitchenFeed()
    {
        // Arrange
        var ana = StudentClientFor("ana-fb");
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff, "cook-fb");
        var kitchenAfter10 = KitchenAfter10("cook-fb");
        var admin = ClientFor(KeycloakRealmRoles.Admin, "admin-fb");

        await CreateProfileAsync(ana, "0744100001");
        var itemId = await CreateOrderableMenuItemAsync();
        var orderId = await PlaceMyOrderAsync(ana, itemId);
        await MarkPickedUpAsync(kitchen, kitchenAfter10, orderId);

        var menuDate = DateOnly.FromDateTime(DateTime.Now.Date.AddDays(2));
        var createMenuRes = await kitchen.PostAsJsonAsync("/api/v2/kitchen/dailymenus", new { Date = menuDate });
        createMenuRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var menu = await createMenuRes.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();
        var addItemRes = await kitchen.PostAsJsonAsync($"/api/v2/kitchen/dailymenus/{menu!.Id}/menuitems", new { MenuItemId = itemId });
        addItemRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act
        var submitRes = await ana.PostAsJsonAsync($"/api/v2/me/orders/{orderId}/feedback", new
        {
            Score = 5,
            Comment = "  Super gustos!  "
        });

        // Assert 201
        submitRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await submitRes.Content.ReadFromJsonAsync<SubmitOrderFeedbackResponse>();
        created!.OrderId.Should().Be(orderId);
        created.Score.Should().Be(5);
        created.Comment.Should().Be("Super gustos!");

        // Duplicate -> 409 Conflict
        var dupRes = await ana.PostAsJsonAsync($"/api/v2/me/orders/{orderId}/feedback", new { Score = 4 });
        dupRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // GET /api/v2/me/orders includes hasFeedback & feedback
        var ordersRes = await ana.GetAsync("/api/v2/me/orders");
        ordersRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var orders = await ordersRes.Content.ReadFromJsonAsync<List<GetOrdersResponse>>();
        orders.Should().ContainSingle();
        orders![0].HasFeedback.Should().BeTrue();
        orders[0].Feedback!.Score.Should().Be(5);
        orders[0].Feedback!.Comment.Should().Be("Super gustos!");

        // Catalog includes averageRating & ratingCount
        var catalogRes = await ana.GetAsync("/api/v2/student/menuitem");
        catalogRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var catalog = await catalogRes.Content.ReadFromJsonAsync<List<GetMenuItemsResponse>>();
        catalog.Should().ContainSingle(i => i.Id == itemId && i.AverageRating == 5.0 && i.RatingCount == 1);

        // GET /api/v2/menus/{date} includes enriched items with rating
        var menuByDateRes = await ana.GetAsync($"/api/v2/menus/{menuDate:yyyy-MM-dd}");
        menuByDateRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var menuByDate = await menuByDateRes.Content.ReadFromJsonAsync<GetDailyMenuByDateResponse>();
        menuByDate!.Items.Should().ContainSingle(i => i.Id == itemId && i.AverageRating == 5.0 && i.RatingCount == 1);

        // GET /api/v2/kitchen/feedback accessible to KitchenStaff & Admin
        var kitchenFeedRes = await kitchen.GetAsync("/api/v2/kitchen/feedback");
        kitchenFeedRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var feed = await kitchenFeedRes.Content.ReadFromJsonAsync<GetKitchenFeedbackResponse>();
        feed!.TotalCount.Should().Be(1);
        feed.AverageScore.Should().Be(5.0);
        feed.Items.Should().ContainSingle(f => f.OrderId == orderId && f.MenuItemNames.Contains("Burger"));

        var adminFeedRes = await admin.GetAsync("/api/v2/kitchen/feedback");
        adminFeedRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_NonPickedUpOrderOrUnauthorizedRoles_When_SubmittingOrReadingFeedback_Then_EnforcesRulesAndPolicies()
    {
        // Arrange
        var ana = StudentClientFor("ana-rules");
        var bob = StudentClientFor("bob-rules");
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff, "cook-rules");

        await CreateProfileAsync(ana, "0744100002");
        await CreateProfileAsync(bob, "0744100003");
        var itemId = await CreateOrderableMenuItemAsync();
        var placedOrderId = await PlaceMyOrderAsync(ana, itemId);

        // Placed order -> 400
        var nonPickedRes = await ana.PostAsJsonAsync($"/api/v2/me/orders/{placedOrderId}/feedback", new { Score = 5 });
        nonPickedRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Another student's order -> 404
        var otherStudentRes = await bob.PostAsJsonAsync($"/api/v2/me/orders/{placedOrderId}/feedback", new { Score = 5 });
        otherStudentRes.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // KitchenStaff cannot call StudentOnly feedback endpoint -> 403
        var kitchenPostRes = await kitchen.PostAsJsonAsync($"/api/v2/me/orders/{placedOrderId}/feedback", new { Score = 5 });
        kitchenPostRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Student cannot call KitchenStaff feedback feed -> 403
        var studentGetFeedRes = await ana.GetAsync("/api/v2/kitchen/feedback");
        studentGetFeedRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Invalid score -> 400
        await MarkPickedUpAsync(kitchen, KitchenAfter10("cook-rules"), placedOrderId);
        var invalidScoreRes = await ana.PostAsJsonAsync($"/api/v2/me/orders/{placedOrderId}/feedback", new { Score = 6 });
        invalidScoreRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
