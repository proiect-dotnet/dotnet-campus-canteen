using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CancelOrder;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.UpdateOrder;
using dotnet_campus_canteen.Features.Stocks.GetStocks;
using dotnet_campus_canteen.Features.Stocks.UpdateStockCount;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Xunit;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class CancelOrderIntegrationTests : IntegrationTestBase
{
    private async Task<(Guid studentId, Guid menuItemId)> SetupStudentAndItemAsync()
    {
        var studentRes = await Client.PostAsJsonAsync("/api/v1/student", new
        {
            FirstName = "Test",
            LastName = "Student",
            PhoneNumber = "+1-555-0199"
        });
        var student = await studentRes.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemRes = await Client.PostAsJsonAsync("/api/v1/menuitem", new
        {
            Name = "Burger Combo",
            Price = 12.00m,
            Currency = Currency.USD,
            Ingredients = new[] { Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese }
        });
        var item = await itemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        // Set ample stocks
        await Client.PutAsJsonAsync($"/api/v1/stocks/{Ingredient.Bun}", new { Quantity = 100 });
        await Client.PutAsJsonAsync($"/api/v1/stocks/{Ingredient.BeefPatty}", new { Quantity = 100 });
        await Client.PutAsJsonAsync($"/api/v1/stocks/{Ingredient.Cheese}", new { Quantity = 100 });

        return (student!.Id, item!.Id);
    }

    private async Task<CreateOrderResponse> CreateOrderAsync(Guid studentId, Guid menuItemId, int quantity = 2)
    {
        var start = DateTime.UtcNow.AddHours(2);
        var res = await Client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = studentId,
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = quantity } }
        });
        return (await res.Content.ReadFromJsonAsync<CreateOrderResponse>())!;
    }

    [Fact]
    public async Task Given_PlacedOrder_When_UserCancelsViaPostCancel_Then_Returns200AndPersistsCancelledAndRestocksIngredients()
    {
        // Arrange
        var (studentId, menuItemId) = await SetupStudentAndItemAsync();
        var order = await CreateOrderAsync(studentId, menuItemId, quantity: 2);

        // Verify stock deducted by 2
        var stockBefore = await Client.GetFromJsonAsync<List<StockDto>>("/api/v1/stocks");
        stockBefore!.First(s => s.Ingredient == Ingredient.Bun).Quantity.Should().Be(98);

        // Act: User cancels the placed order
        var response = await Client.PostAsync($"/api/v1/orders/{order.Id}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<CancelOrderResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(order.Id);
        body.Status.Should().Be(OrderStatus.Cancelled);

        // Check DB persisted status
        using var dbScope = CreateDbScope();
        var savedOrder = await dbScope.Db.Orders.FindAsync(order.Id);
        savedOrder.Should().NotBeNull();
        savedOrder!.Status.Should().Be(OrderStatus.Cancelled);

        // Verify stock is refunded
        var stockAfter = await Client.GetFromJsonAsync<List<StockDto>>("/api/v1/stocks");
        stockAfter.Should().NotBeNull();
        stockAfter!.First(s => s.Ingredient == Ingredient.Bun).Quantity.Should().Be(100);
        stockAfter.First(s => s.Ingredient == Ingredient.BeefPatty).Quantity.Should().Be(100);
        stockAfter.First(s => s.Ingredient == Ingredient.Cheese).Quantity.Should().Be(100);
    }

    [Fact]
    public async Task Given_PlacedOrder_When_StudentCancelsViaStudentOrdersEndpoint_Then_Returns200()
    {
        // Arrange
        var (studentId, menuItemId) = await SetupStudentAndItemAsync();
        var order = await CreateOrderAsync(studentId, menuItemId, quantity: 1);

        // Act: Student cancels via /api/v1/student/orders/{id}/cancel
        var response = await Client.PostAsync($"/api/v1/student/orders/{order.Id}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<CancelOrderResponse>();
        body.Should().NotBeNull();
        body!.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task Given_CookingOrder_When_UserAttemptsToCancelViaApi_Then_Returns400BadRequestAndLeavesStatusCooking()
    {
        // Arrange
        var (studentId, menuItemId) = await SetupStudentAndItemAsync();
        var order = await CreateOrderAsync(studentId, menuItemId, quantity: 1);

        // Kitchen moves order to Cooking
        var kitchenRes = await Client.PutAsJsonAsync($"/api/v1/kitchen/orders/{order.Id}", new { Status = OrderStatus.Cooking });
        kitchenRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify order is now Cooking in DB
        using (var dbScope = CreateDbScope())
        {
            var currentOrder = await dbScope.Db.Orders.FindAsync(order.Id);
            currentOrder!.Status.Should().Be(OrderStatus.Cooking);
        }

        // Act: User attempts to cancel the order while cooking
        var response = await Client.PostAsync($"/api/v1/orders/{order.Id}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadAsStringAsync();
        error.Should().Contain("Cooking");
        error.Should().Contain("Placed");

        // Verify database order status is still Cooking
        using (var dbScope = CreateDbScope())
        {
            var savedOrder = await dbScope.Db.Orders.FindAsync(order.Id);
            savedOrder!.Status.Should().Be(OrderStatus.Cooking);
        }
    }

    [Fact]
    public async Task Given_CookingOrder_When_UpdateOrderToCancelled_Then_Returns400BadRequest()
    {
        // Arrange
        var (studentId, menuItemId) = await SetupStudentAndItemAsync();
        var order = await CreateOrderAsync(studentId, menuItemId, quantity: 1);

        // Kitchen moves order to Cooking
        var kitchenRes = await Client.PutAsJsonAsync($"/api/v1/kitchen/orders/{order.Id}", new { Status = OrderStatus.Cooking });
        kitchenRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act: Try updating status to Cancelled via PUT
        var response = await Client.PutAsJsonAsync($"/api/v1/orders/{order.Id}", new { Status = OrderStatus.Cancelled });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadAsStringAsync();
        error.Should().Contain("Cooking");
    }

    [Fact]
    public async Task Given_CookingOrder_When_OrderReadyAndPickedUp_Then_Succeeds()
    {
        // Arrange
        var (studentId, menuItemId) = await SetupStudentAndItemAsync();
        var order = await CreateOrderAsync(studentId, menuItemId, quantity: 1);

        // Placed -> Cooking
        var cookRes = await Client.PutAsJsonAsync($"/api/v1/kitchen/orders/{order.Id}", new { Status = OrderStatus.Cooking });
        cookRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Cooking -> Ready
        var readyRes = await Client.PutAsJsonAsync($"/api/v1/kitchen/orders/{order.Id}", new { Status = OrderStatus.Ready });
        readyRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Ready -> PickedUp
        var pickupRes = await Client.PutAsJsonAsync($"/api/v1/kitchen/orders/{order.Id}", new { Status = OrderStatus.PickedUp });
        pickupRes.StatusCode.Should().Be(HttpStatusCode.OK);

        using var dbScope = CreateDbScope();
        var savedOrder = await dbScope.Db.Orders.FindAsync(order.Id);
        savedOrder!.Status.Should().Be(OrderStatus.PickedUp);
    }
}
