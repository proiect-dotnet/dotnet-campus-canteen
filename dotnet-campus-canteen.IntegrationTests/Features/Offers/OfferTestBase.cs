using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Features.Me;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Offers;

/// <summary>
/// Arrange helpers for the last-minute offer slices. The test clock is fixed at 09:00 local time today
/// (before the 10:00 order cutoff), so a kitchen no-show happens at 09:00 and its offer is open until 10:00.
/// </summary>
public abstract class OfferTestBase : MeTestBase
{
    protected const string OwnerUser = "owner-ana";
    protected const string ClaimerUser = "claimer-ion";
    protected const string SecondClaimerUser = "claimer-dan";

    protected DateTimeOffset Now => Factory.Services.GetRequiredService<TimeProvider>().GetUtcNow();

    protected DateOnly Today => DateOnly.FromDateTime(Factory.Services.GetRequiredService<TimeProvider>().GetLocalNow().DateTime);

    protected HttpClient AdminClient => ClientFor(KeycloakRealmRoles.Admin, "admin-1");

    /// <summary>Owner places an order for today 12:00 and the kitchen marks it NoShow. Returns the order.</summary>
    protected async Task<CreateOrderResponse> CreateNoShowOrderAsync(Guid menuItemId, int quantity = 1)
    {
        var owner = StudentClientFor(OwnerUser);
        var start = Today.ToDateTime(new TimeOnly(12, 0));
        var res = await owner.PostAsJsonAsync("/api/v2/me/orders", new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = quantity } }
        });
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = (await res.Content.ReadFromJsonAsync<CreateOrderResponse>())!;

        var noShow = await KitchenClient.PostAsync($"/api/v2/kitchen/orders/{order.Id}/no-show", null);
        noShow.StatusCode.Should().Be(HttpStatusCode.OK);
        return order;
    }

    protected async Task<(Guid MenuItemId, Guid OwnerId, Guid ClaimerId)> ArrangeStudentsAndMenuAsync()
    {
        var menuItemId = await CreateOrderableMenuItemAsync();
        var ownerId = await CreateProfileAsync(StudentClientFor(OwnerUser), "0744200001");
        var claimerId = await CreateProfileAsync(StudentClientFor(ClaimerUser), "0744200002");
        return (menuItemId, ownerId, claimerId);
    }

    protected async Task<List<OfferClaim>> ClaimsInDatabaseAsync()
    {
        using var dbScope = CreateDbScope();
        return await dbScope.Db.Set<OfferClaim>().AsNoTracking().ToListAsync();
    }

    protected async Task<Order> OrderInDatabaseAsync(Guid id)
    {
        using var dbScope = CreateDbScope();
        return await dbScope.Db.Orders.AsNoTracking().SingleAsync(o => o.Id == id);
    }

    protected async Task<dotnet_campus_canteen.Domain.Payments.Payment?> PaymentForOrderAsync(Guid orderId)
    {
        using var dbScope = CreateDbScope();
        return await dbScope.Db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.OrderId == orderId);
    }

    protected async Task<int> StockAsync(Ingredient ingredient)
    {
        using var dbScope = CreateDbScope();
        return (await dbScope.Db.Stocks.AsNoTracking().SingleAsync(s => s.Ingredient == ingredient)).Quantity;
    }
}
