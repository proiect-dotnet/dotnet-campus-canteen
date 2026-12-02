using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.ConfirmOrder;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Features.Orders;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Authorization;

/// <summary>
/// Proves the v2 authorization enforcement added in Task 5:
///   - every /api/v2/... route requires a valid token (no token -> 401),
///   - kitchen order-status endpoints require the KitchenStaff role
///     (student -> 403, kitchen-staff -> 2xx),
///   - student order routes require the StudentOnly role (student -> 2xx),
///   - read-only menu/daily browse routes require only Authenticated, so a
///     logged-in student can browse the kitchen menu surface (200),
///   - kitchen write routes require KitchenStaff (student -> 403, kitchen -> 2xx).
///
/// Setup data is seeded through the anonymous v1 surface (via the base-class
/// helpers), which is intentionally unchanged and open.
/// </summary>
public class V2AuthorizationTests : OrderLifecycleTestBase
{
    // ---------- 401: no token on representative v2 routes ----------

    [Fact]
    public async Task Given_NoToken_When_CallingV2StudentRoute_Then_Returns401()
    {
        // Act
        var response = await Client.GetAsync("/api/v2/student");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_NoToken_When_CallingV2KitchenOrdersRoute_Then_Returns401()
    {
        // Act
        var response = await Client.GetAsync("/api/v2/kitchen/orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---------- 403: student token on kitchen order-status endpoint ----------

    [Fact]
    public async Task Given_StudentToken_When_ConfirmingOrderOnV2Kitchen_Then_Returns403AndLeavesOrderPlaced()
    {
        // Arrange
        var id = await CreatePlacedOrderAsync();

        // Act
        var response = await StudentClient.PostAsync($"/api/v2/kitchen/orders/{id}/confirm", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var saved = await FindOrderAsync(id);
        saved!.Status.Should().Be(OrderStatus.Placed);
    }

    // ---------- 2xx: kitchen-staff token on the same order-status endpoint ----------

    [Fact]
    public async Task Given_KitchenToken_When_ConfirmingOrderOnV2Kitchen_Then_Returns200AndPersistsCooking()
    {
        // Arrange
        var id = await CreatePlacedOrderAsync();

        // Act
        var response = await KitchenClient.PostAsync($"/api/v2/kitchen/orders/{id}/confirm", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ConfirmOrderResponse>();
        body!.Status.Should().Be(OrderStatus.Cooking);

        var saved = await FindOrderAsync(id);
        saved!.Status.Should().Be(OrderStatus.Cooking);
    }

    // ---------- 2xx: student token on a v2 student order route ----------

    [Fact]
    public async Task Given_StudentToken_When_CreatingOrderOnV2Student_Then_Returns201AndPersistsOrder()
    {
        // Arrange — seed student + menu item + stock through the open v1 surface.
        var studentRes = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Lia", LastName = "Marin", PhoneNumber = "0711222333" });
        var student = await studentRes.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemRes = await Client.PostAsJsonAsync("/api/v1/kitchen/menuitem", new
        {
            Name = "Wrap",
            Price = 9.50m,
            Currency = Currency.USD,
            Ingredients = new[] { Ingredient.Bun, Ingredient.Cheese }
        });
        var item = await itemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        await Client.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.Bun}", new { Quantity = 100 });
        await Client.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.Cheese}", new { Quantity = 100 });

        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);

        // Act — place the order on the enforced v2 student surface as a student.
        var response = await StudentClient.PostAsJsonAsync("/api/v2/student/orders", new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        order!.Status.Should().Be(OrderStatus.Placed);

        var saved = await FindOrderAsync(order.Id);
        saved.Should().NotBeNull();
        saved!.Status.Should().Be(OrderStatus.Placed);
    }

    // ---------- Authenticated exception: student browsing kitchen read-only route ----------

    [Fact]
    public async Task Given_StudentToken_When_BrowsingV2KitchenMenuItems_Then_Returns200()
    {
        // Act — read-only browse inside the kitchen group requires only Authenticated.
        var response = await StudentClient.GetAsync("/api/v2/kitchen/menuitem");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_NoToken_When_BrowsingV2KitchenMenuItems_Then_Returns401()
    {
        // Act — even the Authenticated browse exception still needs a logged-in user.
        var response = await Client.GetAsync("/api/v2/kitchen/menuitem");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---------- Kitchen write routes: KitchenStaff only ----------

    [Fact]
    public async Task Given_KitchenToken_When_CreatingMenuItemOnV2Kitchen_Then_Returns201AndPersists()
    {
        // Act
        var response = await KitchenClient.PostAsJsonAsync("/api/v2/kitchen/menuitem", new
        {
            Name = "Soup",
            Price = 6.00m,
            Currency = Currency.USD,
            Ingredients = new[] { Ingredient.Cheese }
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var item = await response.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        item.Should().NotBeNull();

        using var dbScope = CreateDbScope();
        var saved = await dbScope.Db.MenuItems.FindAsync(item!.Id);
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_StudentToken_When_CreatingMenuItemOnV2Kitchen_Then_Returns403()
    {
        // Act
        var response = await StudentClient.PostAsJsonAsync("/api/v2/kitchen/menuitem", new
        {
            Name = "Salad",
            Price = 7.00m,
            Currency = Currency.USD,
            Ingredients = new[] { Ingredient.Cheese }
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ---------- Sanity: v1 remains anonymous ----------

    [Fact]
    public async Task Given_NoToken_When_CallingV1StudentRoute_Then_Returns200()
    {
        // Act — v1 is intentionally left anonymous and unchanged.
        var response = await Client.GetAsync("/api/v1/student");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
