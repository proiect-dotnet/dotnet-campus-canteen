using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class ConcurrentOrderTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_TwoStudentsOrderingLastPortionConcurrently_When_BothOrdersPlaced_Then_OnlyOneSucceedsAndOneFailsWithInsufficientStock()
    {
        // Arrange
        // 1. Seed two students
        var s1Response = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Student", LastName = "One", PhoneNumber = "0700000011" });
        var student1 = await s1Response.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var s2Response = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Student", LastName = "Two", PhoneNumber = "0700000012" });
        var student2 = await s2Response.Content.ReadFromJsonAsync<CreateStudentResponse>();

        // 2. Seed French Fries menu item requiring 1 Potato
        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem", new
        {
            Name = "French Fries",
            Price = 3.50m,
            Currency = Currency.EUR,
            Ingredients = new[] { Ingredient.Potato }
        });
        var menuItem = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        // 3. Set stock of Potato to exactly 1 portion
        var stockResponse = await Client.PutAsJsonAsync("/api/v1/stocks/Potato", new { Quantity = 1 });
        stockResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var pickupStart = DateTime.UtcNow.AddHours(2);
        var pickupEnd = pickupStart.AddMinutes(15);

        var orderRequest1 = new
        {
            StudentId = student1!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupEnd },
            Lines = new[] { new { MenuItemId = menuItem!.Id, Quantity = 1 } }
        };

        var orderRequest2 = new
        {
            StudentId = student2!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupEnd },
            Lines = new[] { new { MenuItemId = menuItem.Id, Quantity = 1 } }
        };

        // Act - Both students order the last portion at the exact same time
        var task1 = Client.PostAsJsonAsync("/api/v1/orders", orderRequest1);
        var task2 = Client.PostAsJsonAsync("/api/v1/orders", orderRequest2);

        var responses = await Task.WhenAll(task1, task2);

        // Assert
        // Exactly one student gets the order (201 Created), the other gets rejected (400 Bad Request)
        responses.Should().ContainSingle(r => r.StatusCode == HttpStatusCode.Created);
        responses.Should().ContainSingle(r => r.StatusCode == HttpStatusCode.BadRequest);

        var failedResponse = responses.Single(r => r.StatusCode == HttpStatusCode.BadRequest);
        var errorMessage = await failedResponse.Content.ReadAsStringAsync();
        errorMessage.Should().Contain("Not enough stock for ingredient 'Potato'");
        errorMessage.Should().Contain("Available: 0");

        // Verify database state: exactly 1 order placed, 0 stock remaining
        using var dbScope = CreateDbScope();
        dbScope.Db.Orders.Count().Should().Be(1);

        var remainingStock = await dbScope.Db.Stocks.FindAsync(Ingredient.Potato);
        remainingStock.Should().NotBeNull();
        remainingStock!.Quantity.Should().Be(0);
    }
}
