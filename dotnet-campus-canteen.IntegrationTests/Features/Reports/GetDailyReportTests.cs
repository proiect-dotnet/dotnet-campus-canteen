using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Reports.GetDailyReport;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Reports;

public class GetDailyReportTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_OrdersSeeded_When_GetDailyReport_Then_Returns200WithAggregates()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Report", LastName = "Student", PhoneNumber = "0700000099" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Pizza Slice", Price = 7.50m, Currency = Currency.USD });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var pickupStart = DateTime.UtcNow.AddHours(2);
        var orderRequest = new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 2 } }
        };

        var createResponse = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var dateParam = DateOnly.FromDateTime(pickupStart).ToString("yyyy-MM-dd");

        // Act
        var response = await Client.GetAsync($"/api/v1/reports/daily?date={dateParam}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var report = await response.Content.ReadFromJsonAsync<GetDailyReportResponse>();
        report.Should().NotBeNull();
        report!.Date.Should().Be(DateOnly.FromDateTime(pickupStart));
        report.TotalOrders.Should().Be(1);
        report.PlacedOrdersCount.Should().Be(1);
        report.TotalRevenue.Should().Be(15.00m);
        report.ItemsSold.Should().ContainSingle(i => i.MenuItemId == item.Id && i.PortionsSold == 2 && i.Revenue == 15.00m);
    }

    [Fact]
    public async Task Given_AdminStatisticsRoute_When_GetDailyReport_Then_Returns200()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/admin/statistics/daily");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var report = await response.Content.ReadFromJsonAsync<GetDailyReportResponse>();
        report.Should().NotBeNull();
    }
}
