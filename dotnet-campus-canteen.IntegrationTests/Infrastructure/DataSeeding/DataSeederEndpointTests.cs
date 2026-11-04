using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Stocks.GetStocks;
using dotnet_campus_canteen.Features.Students.GetStudents;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace dotnet_campus_canteen.Tests.Infrastructure.DataSeeding;

public class DataSeederEndpointTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_SeededDatabase_When_CallingEndpoints_Then_ReturnsSeededEntities()
    {
        // Arrange
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var seeder = scope.ServiceProvider.GetRequiredService<IDataSeeder>();

            await seeder.SeedAsync(db, new DataSeederOptions
            {
                StudentCount = 10,
                MenuItemCount = 8,
                DailyMenuCount = 3,
                OrderCount = 5,
                Seed = 42
            });
        }

        // Act & Assert Students
        var studentResponse = await Client.GetAsync("/api/v1/student");
        studentResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var students = await studentResponse.Content.ReadFromJsonAsync<List<GetStudentsResponse>>();
        students.Should().NotBeNull();
        students!.Should().HaveCount(10);

        // Act & Assert MenuItems
        var itemResponse = await Client.GetAsync("/api/v1/menuitem");
        itemResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var items = await itemResponse.Content.ReadFromJsonAsync<List<GetMenuItemsResponse>>();
        items.Should().NotBeNull();
        items!.Should().HaveCount(8);

        // Act & Assert Orders
        var orderResponse = await Client.GetAsync("/api/v1/orders");
        orderResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var orders = await orderResponse.Content.ReadFromJsonAsync<List<GetOrdersResponse>>();
        orders.Should().NotBeNull();
        orders!.Should().HaveCount(5);

        // Act & Assert Stocks
        var stockResponse = await Client.GetAsync("/api/v1/stocks");
        stockResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var stocks = await stockResponse.Content.ReadFromJsonAsync<List<StockDto>>();
        stocks.Should().NotBeNull();
        stocks!.Should().HaveCount(12);
    }
}
