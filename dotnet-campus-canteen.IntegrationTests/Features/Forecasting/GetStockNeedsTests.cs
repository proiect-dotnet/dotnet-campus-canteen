// Features/Forecasting/GetStockNeedsTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;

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
