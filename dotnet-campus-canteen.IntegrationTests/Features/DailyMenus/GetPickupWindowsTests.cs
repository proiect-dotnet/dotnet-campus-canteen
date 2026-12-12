using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Features.DailyMenus.GetPickupWindows;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Features.Me;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class GetPickupWindowsTests : MeTestBase
{
    [Fact]
    public async Task Given_UnauthenticatedCaller_When_GetPickupWindows_Then_Returns401()
    {
        // Arrange
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));

        // Act
        var response = await Client.GetAsync($"/api/v2/menus/{date:yyyy-MM-dd}/pickup-windows");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_ActiveAndCancelledOrders_When_GetPickupWindows_Then_ExcludesCancelledFromBookedCount()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana-windows");
        await CreateProfileAsync(ana, "0744100001");

        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var slotStart = tomorrow.ToDateTime(new TimeOnly(12, 0));
        var payload = new
        {
            PickupWindow = new { Start = slotStart, End = slotStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = itemId, Quantity = 1 } }
        };

        var orderIds = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var res = await ana.PostAsJsonAsync("/api/v2/me/orders", payload);
            res.StatusCode.Should().Be(HttpStatusCode.Created);
            var created = await res.Content.ReadFromJsonAsync<CreateOrderResponse>();
            orderIds.Add(created!.Id);
        }

        // Cancel one order — it must free a spot
        var cancelRes = await ana.PostAsync($"/api/v2/me/orders/{orderIds[0]}/cancel", null);
        cancelRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act
        var response = await ana.GetAsync($"/api/v2/menus/{tomorrow:yyyy-MM-dd}/pickup-windows");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var windows = await response.Content.ReadFromJsonAsync<List<PickupWindowCapacityDto>>();
        windows.Should().NotBeNull();
        windows!.Should().HaveCount(16);

        var target = windows.Single(w => w.WindowStart == slotStart);
        target.WindowEnd.Should().Be(slotStart.AddMinutes(15));
        target.BookedCount.Should().Be(2);
        target.MaxCapacity.Should().Be(20);
        target.RemainingSpots.Should().Be(18);
        target.IsFull.Should().BeFalse();

        var emptySlot = windows.Single(w => w.WindowStart == tomorrow.ToDateTime(new TimeOnly(11, 0)));
        emptySlot.BookedCount.Should().Be(0);
        emptySlot.RemainingSpots.Should().Be(20);
        emptySlot.IsFull.Should().BeFalse();
    }

    [Fact]
    public async Task Given_FullPickupWindow_When_GetPickupWindows_Then_IsFullTrueAndCancellingFreesSpot()
    {
        // Arrange: configure MaxOrdersPerWindow = 15 (minimum configurable limit)
        const int maxCapacity = 15;
        using var customFactory = Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.Configure<PickupWindowOptions>(o => o.MaxOrdersPerWindow = maxCapacity)));

        var adminClient = customFactory.CreateClient();
        var student = customFactory.CreateClient();
        student.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, KeycloakRealmRoles.Student);
        student.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "ana-full-slot");

        var profileRes = await student.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "0744100002" });
        profileRes.EnsureSuccessStatusCode();

        var itemRes = await adminClient.PostAsJsonAsync("/api/v1/kitchen/menuitem", new
        {
            Name = "Pasta",
            Price = 10.00m,
            Currency = Currency.EUR,
            Ingredients = new[] { Ingredient.Tomato }
        });
        itemRes.EnsureSuccessStatusCode();
        var item = await itemRes.Content.ReadFromJsonAsync<dotnet_campus_canteen.Features.MenuItems.CreateMenuItem.CreateMenuItemResponse>();
        await adminClient.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.Tomato}", new { Quantity = 100 });

        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var slotStart = tomorrow.ToDateTime(new TimeOnly(12, 0));
        var payload = new
        {
            PickupWindow = new { Start = slotStart, End = slotStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
        };

        Guid firstOrderId = Guid.Empty;
        for (var i = 0; i < maxCapacity; i++)
        {
            var orderRes = await student.PostAsJsonAsync("/api/v2/me/orders", payload);
            orderRes.StatusCode.Should().Be(HttpStatusCode.Created);
            if (i == 0)
            {
                firstOrderId = (await orderRes.Content.ReadFromJsonAsync<CreateOrderResponse>())!.Id;
            }
        }

        // Act 1: Full window
        var fullResponse = await student.GetAsync($"/api/v2/menus/{tomorrow:yyyy-MM-dd}/pickup-windows");
        fullResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var fullWindows = await fullResponse.Content.ReadFromJsonAsync<List<PickupWindowCapacityDto>>();
        var fullSlot = fullWindows!.Single(w => w.WindowStart == slotStart);
        fullSlot.BookedCount.Should().Be(maxCapacity);
        fullSlot.MaxCapacity.Should().Be(maxCapacity);
        fullSlot.RemainingSpots.Should().Be(0);
        fullSlot.IsFull.Should().BeTrue();

        // Act 2: Cancel 1 order and re-check
        var cancelRes = await student.PostAsync($"/api/v2/me/orders/{firstOrderId}/cancel", null);
        cancelRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var reopenedResponse = await student.GetAsync($"/api/v2/menus/{tomorrow:yyyy-MM-dd}/pickup-windows");
        reopenedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var reopenedWindows = await reopenedResponse.Content.ReadFromJsonAsync<List<PickupWindowCapacityDto>>();
        var reopenedSlot = reopenedWindows!.Single(w => w.WindowStart == slotStart);
        reopenedSlot.BookedCount.Should().Be(maxCapacity - 1);
        reopenedSlot.RemainingSpots.Should().Be(1);
        reopenedSlot.IsFull.Should().BeFalse();
    }
}
