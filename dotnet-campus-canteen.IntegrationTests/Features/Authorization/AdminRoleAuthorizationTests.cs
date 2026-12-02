using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;
using dotnet_campus_canteen.Features.Forecasting.GetOrderHistory;
using dotnet_campus_canteen.Features.Reports.GetDailyReport;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Features.Me;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Authorization;

/// <summary>
/// The admin role: it reaches the admin-only report, it may also do kitchen work
/// (KitchenStaff accepts admin), and kitchen staff cannot reach admin routes.
/// Also covers the forecast history slice used by the forecast chart.
/// </summary>
public class AdminRoleAuthorizationTests : MeTestBase
{
    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

    [Fact]
    public async Task Given_NoToken_When_GetAdminDailyReport_Then_Returns401()
    {
        // Act
        var response = await Client.GetAsync($"/api/v2/admin/reports/daily?date={Today}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await CountOrdersAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_KitchenStaff_When_GetAdminDailyReport_Then_Returns403()
    {
        // Act
        var response = await KitchenClient.GetAsync($"/api/v2/admin/reports/daily?date={Today}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await CountOrdersAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_Admin_When_GetAdminDailyReport_Then_Returns200WithReportForThatDay()
    {
        // Arrange
        var admin = ClientFor(KeycloakRealmRoles.Admin, "admin-1");

        // Act
        var response = await admin.GetAsync($"/api/v2/admin/reports/daily?date={Today}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetDailyReportResponse>();
        body!.Date.Should().Be(DateOnly.FromDateTime(DateTime.UtcNow));
        body.TotalOrders.Should().Be(0);

        (await CountOrdersAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_Admin_When_ConfirmingOrderOnV2Kitchen_Then_Returns200AndPersistsCooking()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0755000001");
        var orderId = await PlaceMyOrderAsync(ana, itemId);
        var admin = ClientFor(KeycloakRealmRoles.Admin, "admin-1");

        // Act
        var response = await admin.PostAsync($"/api/v2/kitchen/orders/{orderId}/confirm", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var dbScope = CreateDbScope();
        (await dbScope.Db.Orders.FindAsync(orderId))!.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public async Task Given_KitchenStaff_When_GetOrderHistory_Then_Returns200EndingTheDayBeforeTheForecast()
    {
        // Act
        var response = await KitchenClient.GetAsync("/api/v2/kitchen/forecast/orders/history?days=14");
        var forecast = await KitchenClient.GetFromJsonAsync<List<GetOrderForecastResponse>>("/api/v2/kitchen/forecast/orders?days=1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetOrderHistoryResponse>>();
        body.Should().HaveCount(14);
        body!.Select(h => h.Date).Should().BeInAscendingOrder();
        body[^1].Date.AddDays(1).Should().Be(forecast![0].Date);

        (await CountOrdersAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_Student_When_GetOrderHistory_Then_Returns403()
    {
        // Act
        var response = await StudentClient.GetAsync("/api/v2/kitchen/forecast/orders/history");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await CountOrdersAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public async Task Given_HistoryLengthOutOfRange_When_GetOrderHistory_Then_Returns400(int days)
    {
        // Act
        var response = await KitchenClient.GetAsync($"/api/v2/kitchen/forecast/orders/history?days={days}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await response.Content.ReadAsStringAsync()).Should().Contain("between 1 and 365");
        (await CountOrdersAsync()).Should().Be(0);
    }
}
