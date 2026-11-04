// Features/Forecasting/GetStockNeedsTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;
using dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.Forecasting;

public class GetStockNeedsTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_MenuItemWithIngredients_When_GetStockNeeds_Then_Returns200WithNeedsComparedToStock()
    {
        // Arrange
        var request = new
        {
            Name = "Chicken Burger",
            Price = 6.50m,
            Currency = Currency.EUR,
            Ingredients = new[] { Ingredient.Bun, Ingredient.Chicken, Ingredient.Chicken }
        };
        await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Act
        var response = await Client.GetAsync("/api/v1/forecast/stock-needs?days=7");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetStockNeedsResponse>();
        body.Should().NotBeNull();
        body!.Days.Should().Be(7);
        body.MenuItemCount.Should().Be(1);
        body.TotalPredictedOrders.Should().BePositive();

        var chicken = body.Ingredients.Single(n => n.Ingredient == Ingredient.Chicken);
        chicken.Needed.Should().Be(2 * body.TotalPredictedOrders);
        chicken.InStock.Should().Be(40);
        chicken.Shortage.Should().Be(Math.Max(0, chicken.Needed - chicken.InStock));
        body.Ingredients.Single(n => n.Ingredient == Ingredient.Bun).Needed.Should().Be(body.TotalPredictedOrders);
        body.Ingredients.Single(n => n.Ingredient == Ingredient.Rice).Should().Be(new StockNeedDto(Ingredient.Rice, 0, 90, 0));

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        (await db.Stocks.FindAsync(Ingredient.Chicken))!.Quantity.Should().Be(40);
        (await db.Stocks.FindAsync(Ingredient.Bun))!.Quantity.Should().Be(80);
    }

    [Fact]
    public async Task Given_TwoProductsSharingAnIngredient_When_GetStockNeeds_Then_NeedIsSumOfProductForecastsTimesUsageAndStockIsUnchanged()
    {
        // Arrange
        var bowl = new { Name = "Rice Bowl", Price = 6.50m, Currency = Currency.EUR, Ingredients = new[] { Ingredient.Rice, Ingredient.Egg } };
        var breakfast = new { Name = "Egg Breakfast", Price = 5.00m, Currency = Currency.EUR, Ingredients = new[] { Ingredient.Egg, Ingredient.Egg } };
        var bowlId = (await (await Client.PostAsJsonAsync("/api/v1/menuitem", bowl)).Content.ReadFromJsonAsync<CreateMenuItemResponse>())!.Id;
        var breakfastId = (await (await Client.PostAsJsonAsync("/api/v1/menuitem", breakfast)).Content.ReadFromJsonAsync<CreateMenuItemResponse>())!.Id;
        var forecasts = await Client.GetFromJsonAsync<List<GetMenuItemForecastResponse>>("/api/v1/forecast/menuitems?days=7");
        var bowlPortions = forecasts!.Single(f => f.MenuItemId == bowlId).Forecast.Sum(d => d.PredictedPortions);
        var breakfastPortions = forecasts!.Single(f => f.MenuItemId == breakfastId).Forecast.Sum(d => d.PredictedPortions);

        // Act
        var response = await Client.GetAsync("/api/v1/forecast/stock-needs?days=7");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetStockNeedsResponse>();
        body!.TotalPredictedOrders.Should().Be(bowlPortions + breakfastPortions);
        body.Ingredients.Single(n => n.Ingredient == Ingredient.Egg).Needed.Should().Be(bowlPortions + 2 * breakfastPortions);
        body.Ingredients.Single(n => n.Ingredient == Ingredient.Rice).Needed.Should().Be(bowlPortions);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        (await db.Stocks.FindAsync(Ingredient.Rice))!.Quantity.Should().Be(90);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public async Task Given_DaysOutOfRange_When_GetStockNeeds_Then_Returns400AndDatabaseUnchanged(int days)
    {
        // Arrange
        var url = $"/api/v1/forecast/stock-needs?days={days}";

        // Act
        var response = await Client.GetAsync(url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var message = await response.Content.ReadAsStringAsync();
        message.Should().Contain("between 1 and 14 days");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        (await db.Stocks.FindAsync(Ingredient.Chicken))!.Quantity.Should().Be(40);
    }
}
