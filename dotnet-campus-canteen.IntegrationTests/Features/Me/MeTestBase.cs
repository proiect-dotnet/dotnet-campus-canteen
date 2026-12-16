using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Me.CreateMyProfile;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Features.Me;

/// <summary>
/// Shared Arrange helpers for the /api/v2/me slices. A caller is identified by the
/// TestAuthHandler headers: X-Test-Role (role) and X-Test-User (the "sub" claim).
/// </summary>
public abstract class MeTestBase : IntegrationTestBase
{
    protected HttpClient ClientFor(string role, string? userId = null)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        if (userId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);
        }

        return client;
    }

    protected HttpClient StudentClientFor(string userId) => ClientFor(KeycloakRealmRoles.Student, userId);

    protected async Task<Guid> CreateProfileAsync(HttpClient client, string phoneNumber)
    {
        var res = await client.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = phoneNumber });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<CreateMyProfileResponse>();
        return body!.StudentId;
    }

    /// <summary>Creates one menu item with plenty of stock, through the anonymous v1 surface.</summary>
    protected async Task<Guid> CreateOrderableMenuItemAsync()
    {
        var itemRes = await Client.PostAsJsonAsync("/api/v1/kitchen/menuitem", new
        {
            Name = "Burger",
            Price = 12.00m,
            Currency = Currency.USD,
            Ingredients = new[] { Ingredient.Bun, Ingredient.BeefPatty }
        });
        var item = await itemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        await Client.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.Bun}", new { Quantity = 100 });
        await Client.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.BeefPatty}", new { Quantity = 100 });
        return item!.Id;
    }

    protected static object TomorrowOrder(Guid menuItemId)
    {
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);
        return new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        };
    }

    /// <summary>
    /// A tomorrow order carrying an explicit PaymentMethod. The enum travels as a number
    /// (Cash=0, Card=1), matching the wire format the v2/me slice expects.
    /// </summary>
    protected static object TomorrowOrder(Guid menuItemId, PaymentMethod paymentMethod)
    {
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);
        return new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } },
            PaymentMethod = paymentMethod,
        };
    }

    protected async Task<Guid> PlaceMyOrderAsync(HttpClient client, Guid menuItemId)
    {
        var res = await client.PostAsJsonAsync("/api/v2/me/orders", TomorrowOrder(menuItemId));
        res.EnsureSuccessStatusCode();
        var order = await res.Content.ReadFromJsonAsync<CreateOrderResponse>();
        return order!.Id;
    }

    protected async Task<StudentAccount?> FindAccountAsync(string userId)
    {
        using var dbScope = CreateDbScope();
        return await dbScope.Db.Set<StudentAccount>().AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId);
    }

    protected async Task<int> CountOrdersAsync()
    {
        using var dbScope = CreateDbScope();
        return await dbScope.Db.Orders.CountAsync();
    }
}
