// Features/Forecasting/GetMenuItemForecastTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.Forecasting;

public class GetMenuItemForecastTests : IntegrationTestBase
{
    private async Task<Guid> CreateMenuItem(string name, params Ingredient[] ingredients)
    {
        var request = new { Name = name, Price = 6.50m, Currency = Currency.EUR, Ingredients = ingredients };
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);
        var body = await response.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        return body!.Id;
    }

    [Fact]
    public async Task Given_TwoMenuItems_When_GetMenuItemForecast_Then_Returns200WithEveryProductAndDay()
    {
        // Arrange
        var soup = await CreateMenuItem("Soup", Ingredient.Tomato);
        var fries = await CreateMenuItem("Fries", Ingredient.Potato);

        // Act
        var response = await Client.GetAsync("/api/v1/forecast/menuitems?days=7");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetMenuItemForecastResponse>>();
        body.Should().NotBeNull();
        body!.Select(f => f.MenuItemId).Should().BeEquivalentTo(new[] { soup, fries });
        body.Should().OnlyContain(f => f.Forecast.Count == 7);
        body.Should().OnlyContain(f => f.Method == "ssa" || f.Method == "baseline");
        body.SelectMany(f => f.Forecast).Should().OnlyContain(d => 0 <= d.LowerBound && d.LowerBound <= d.PredictedPortions && d.PredictedPortions <= d.UpperBound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().HaveCount(2);
        db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExistingMenuItemId_When_GetMenuItemForecast_Then_Returns200WithTheSameForecastAsInTheFullList()
    {
        // Arrange
        var soup = await CreateMenuItem("Soup", Ingredient.Tomato);
        await CreateMenuItem("Fries", Ingredient.Potato);
        var all = await Client.GetFromJsonAsync<List<GetMenuItemForecastResponse>>("/api/v1/forecast/menuitems?days=7");

        // Act
        var response = await Client.GetAsync($"/api/v1/forecast/menuitems?menuItemId={soup}&days=7");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetMenuItemForecastResponse>>();
        body.Should().ContainSingle();
        body!.Single().Should().BeEquivalentTo(all!.Single(f => f.MenuItemId == soup));
        body.Single().Name.Should().Be("Soup");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_NoDays_When_GetMenuItemForecast_Then_Returns200WithSevenDays()
    {
        // Arrange
        await CreateMenuItem("Soup", Ingredient.Tomato);

        // Act
        var response = await Client.GetAsync("/api/v1/forecast/menuitems");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetMenuItemForecastResponse>>();
        body!.Single().Forecast.Should().HaveCount(7);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public async Task Given_DaysOutOfRange_When_GetMenuItemForecast_Then_Returns400AndDatabaseUnchanged(int days)
    {
        // Arrange
        var url = $"/api/v1/forecast/menuitems?days={days}";

        // Act
        var response = await Client.GetAsync(url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var message = await response.Content.ReadAsStringAsync();
        message.Should().Contain("between 1 and 14 days");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownMenuItemId_When_GetMenuItemForecast_Then_Returns404AndDatabaseUnchanged()
    {
        // Arrange
        await CreateMenuItem("Soup", Ingredient.Tomato);
        var unknown = Guid.Parse("00000000-0000-0000-0000-000000000099");

        // Act
        var response = await Client.GetAsync($"/api/v1/forecast/menuitems?menuItemId={unknown}&days=7");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var message = await response.Content.ReadAsStringAsync();
        message.Should().Contain(unknown.ToString());

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().ContainSingle();
    }
}
