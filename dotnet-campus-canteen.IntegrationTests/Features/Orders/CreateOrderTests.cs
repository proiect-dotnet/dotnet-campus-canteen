// Features/Orders/CreateOrderTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class CreateOrderTests : IntegrationTestBase
{
    private async Task<(Guid studentId, Guid menuItemId)> SeedStudentAndMenuItemAsync()
    {
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Test", LastName = "Student", PhoneNumber = "0700000001" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Test Item", Price = 5.00m, Currency = Currency.EUR });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        return (student!.Id, item!.Id);
    }

    [Fact]
    public async Task Given_ValidRequest_When_CreateOrder_Then_Returns201AndPersistsOrder()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();
        var pickupStart = DateTime.UtcNow.AddHours(1);
        var pickupEnd = pickupStart.AddMinutes(15);

        var request = new
        {
            StudentId = studentId,
            PickupWindow = new { Start = pickupStart, End = pickupEnd },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 2 } }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        body.Should().NotBeNull();
        body!.StudentId.Should().Be(studentId);
        body.Status.Should().Be(OrderStatus.Placed);
        body.Lines.Should().HaveCount(1);
        body.Lines[0].MenuItemId.Should().Be(menuItemId);
        body.Lines[0].Quantity.Should().Be(2);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Orders.FindAsync(body.Id);
        saved.Should().NotBeNull();
        saved!.StudentId.Should().Be(studentId);
        saved.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public async Task Given_NonExistentStudent_When_CreateOrder_Then_Returns404AndDatabaseUnchanged()
    {
        // Arrange
        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Item", Price = 5.00m, Currency = Currency.EUR });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var nonExistentStudentId = Guid.NewGuid();
        var pickupStart = DateTime.UtcNow.AddHours(1);
        var request = new
        {
            StudentId = nonExistentStudentId,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NonExistentMenuItem_When_CreateOrder_Then_Returns404AndDatabaseUnchanged()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Test", LastName = "Student", PhoneNumber = "0700000001" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var pickupStart = DateTime.UtcNow.AddHours(1);
        var request = new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = Guid.NewGuid(), Quantity = 1 } }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_InvalidPickupWindowDuration_When_CreateOrder_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();
        var pickupStart = DateTime.UtcNow.AddHours(1);
        // Duration not 15 minutes
        var pickupEnd = pickupStart.AddMinutes(30);

        var request = new
        {
            StudentId = studentId,
            PickupWindow = new { Start = pickupStart, End = pickupEnd },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoLines_When_CreateOrder_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Test", LastName = "Student", PhoneNumber = "0700000001" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var pickupStart = DateTime.UtcNow.AddHours(1);
        var request = new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = Array.Empty<object>()
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CrowdedPickupWindow_When_CreateOrder_Then_Returns400WithSuggestedWindowAndDatabaseUnchanged()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();
        var pickupStart = DateTime.UtcNow.AddHours(2);
        var pickupEnd = pickupStart.AddMinutes(15);

        // Seed 20 orders in this pickup window (default capacity limit)
        for (int i = 0; i < 20; i++)
        {
            var seedResponse = await Client.PostAsJsonAsync("/api/v1/orders", new
            {
                StudentId = studentId,
                PickupWindow = new { Start = pickupStart, End = pickupEnd },
                Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
            });
            seedResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        var orderRequest = new
        {
            StudentId = studentId,
            PickupWindow = new { Start = pickupStart, End = pickupEnd },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        };

        // Act - Attempt 21st order
        var response = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var error = await response.Content.ReadAsStringAsync();
        error.Should().Contain("Pickup window is too crowded");
        error.Should().Contain("Closest available pickup window is");
        error.Should().Contain(pickupEnd.ToString("s"));

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Count().Should().Be(20);
    }

    [Fact]
    public async Task Given_CancelledOrdersInWindow_When_CreateOrder_Then_DoesNotCountCancelledOrders()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();
        var pickupStart = DateTime.UtcNow.AddHours(2);
        var pickupEnd = pickupStart.AddMinutes(15);

        Guid firstOrderId = Guid.Empty;
        for (int i = 0; i < 20; i++)
        {
            var seedResponse = await Client.PostAsJsonAsync("/api/v1/orders", new
            {
                StudentId = studentId,
                PickupWindow = new { Start = pickupStart, End = pickupEnd },
                Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
            });
            seedResponse.StatusCode.Should().Be(HttpStatusCode.Created);
            if (i == 0)
            {
                var body = await seedResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();
                firstOrderId = body!.Id;
            }
        }

        // Cancel the first order
        var cancelResponse = await Client.PutAsJsonAsync($"/api/v1/orders/{firstOrderId}", new
        {
            Status = OrderStatus.Cancelled
        });
        cancelResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act - Place an order now that one has been cancelled
        var response = await Client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = studentId,
            PickupWindow = new { Start = pickupStart, End = pickupEnd },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private HttpClient CreateClientWithClock(FakeTimeProvider clock) =>
        Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            var descriptors = s.Where(d => d.ServiceType == typeof(TimeProvider)).ToList();
            foreach (var d in descriptors)
            {
                s.Remove(d);
            }

            s.AddSingleton<TimeProvider>(clock);
        })).CreateClient();

    [Fact]
    public async Task Given_StudentWith3RecentNoShows_When_CreateOrder_Then_Returns400AndDoesNotDeductStockOrPersistOrder()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
        var client = CreateClientWithClock(clock);

        var studentResponse = await client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Penalty", LastName = "Student", PhoneNumber = "0700000099" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Penalty Fries", Price = 5.00m, Currency = Currency.EUR, Ingredients = new[] { Ingredient.Potato } });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var stockResponse = await client.PutAsJsonAsync("/api/v1/stocks/Potato", new { Quantity = 5 });
        stockResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var pickupStart = clock.GetUtcNow().UtcDateTime.AddHours(2);
        for (int i = 0; i < 3; i++)
        {
            var seedOrderResponse = await client.PostAsJsonAsync("/api/v1/orders", new
            {
                StudentId = student!.Id,
                PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
                Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
            });
            seedOrderResponse.StatusCode.Should().Be(HttpStatusCode.Created);
            var created = await seedOrderResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();

            clock.Advance(TimeSpan.FromMinutes(1));
            var noShowResponse = await client.PostAsync($"/api/v1/kitchen/orders/{created!.Id}/no-show", null);
            noShowResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var expectedRestrictedUntil = clock.GetUtcNow().AddDays(7);

        // Act
        var blockedOrderResponse = await client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
        });

        // Assert
        blockedOrderResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errorBody = await blockedOrderResponse.Content.ReadAsStringAsync();
        errorBody.Should().Contain("temporarily suspended");
        errorBody.Should().Contain("3 no-show");
        errorBody.Should().Contain(expectedRestrictedUntil.ToString("O"));

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Count(o => o.StudentId == student.Id).Should().Be(3);
        var remainingStock = await db.Stocks.FindAsync(Ingredient.Potato);
        remainingStock!.Quantity.Should().Be(2);
    }

    [Fact]
    public async Task Given_StudentWith3NoShowsAnd8DaysElapsed_When_CreateOrder_Then_Returns201AndPersistsOrder()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
        var client = CreateClientWithClock(clock);

        var studentResponse = await client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Recovered", LastName = "Student", PhoneNumber = "0700000098" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Recovered Fries", Price = 5.00m, Currency = Currency.EUR });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var initialPickupStart = clock.GetUtcNow().UtcDateTime.AddHours(2);
        for (int i = 0; i < 3; i++)
        {
            var seedOrderResponse = await client.PostAsJsonAsync("/api/v1/orders", new
            {
                StudentId = student!.Id,
                PickupWindow = new { Start = initialPickupStart, End = initialPickupStart.AddMinutes(15) },
                Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
            });
            seedOrderResponse.StatusCode.Should().Be(HttpStatusCode.Created);
            var created = await seedOrderResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();

            var noShowResponse = await client.PostAsync($"/api/v1/kitchen/orders/{created!.Id}/no-show", null);
            noShowResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        clock.Advance(TimeSpan.FromDays(8));
        var newPickupStart = clock.GetUtcNow().UtcDateTime.AddHours(2);

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = newPickupStart, End = newPickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Count(o => o.StudentId == student.Id).Should().Be(4);
    }
}
