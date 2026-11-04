// Features/Forecasting/GetOrderForecastTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;

namespace dotnet_campus_canteen.Tests.Features.Forecasting;

public class GetOrderForecastTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ValidDays_When_GetOrderForecast_Then_Returns200WithOnePredictionPerConsecutiveDay()
    {
        // Arrange
        var days = 7;

        // Act
        var response = await Client.GetAsync($"/api/v1/forecast/orders?days={days}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetOrderForecastResponse>>();
        body.Should().NotBeNull();
        body!.Should().HaveCount(days);
        body.Should().OnlyContain(d => d.PredictedOrders >= 0);
        body[^1].Date.Should().Be(body[0].Date.AddDays(days - 1));
        body.Select(d => d.Date).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ValidDays_When_GetOrderForecast_Then_EveryDayHasAValidConfidenceInterval()
    {
        // Arrange
        var days = 7;

        // Act
        var response = await Client.GetAsync($"/api/v1/forecast/orders?days={days}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetOrderForecastResponse>>();
        body.Should().NotBeNull();
        body!.Should().OnlyContain(d => 0 <= d.LowerBound && d.LowerBound <= d.PredictedOrders && d.PredictedOrders <= d.UpperBound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public async Task Given_DaysOutOfRange_When_GetOrderForecast_Then_Returns400AndDatabaseUnchanged(int days)
    {
        // Arrange
        var url = $"/api/v1/forecast/orders?days={days}";

        // Act
        var response = await Client.GetAsync(url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var message = await response.Content.ReadAsStringAsync();
        message.Should().Contain("between 1 and 14 days");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }
}
