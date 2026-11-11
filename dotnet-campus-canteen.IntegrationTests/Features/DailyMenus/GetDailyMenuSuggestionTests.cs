// Features/DailyMenus/GetDailyMenuSuggestionTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using dotnet_campus_canteen.Domain.MenuSuggestions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public class GetDailyMenuSuggestionTests : IntegrationTestBase
{
    private const string Url = "/api/v1/kitchen/dailymenus/suggestion";

    // The handler uses the local date of the server clock, like DailyMenu.Create.
    private static readonly DateOnly Tomorrow = DateOnly.FromDateTime(DateTime.Now).AddDays(1);

    private async Task<Guid> CreateMenuItem(string name, params Ingredient[] ingredients)
    {
        var request = new { Name = name, Price = 6.50m, Currency = Currency.EUR, Ingredients = ingredients };
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);
        var body = await response.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        return body!.Id;
    }

    private async Task SetStock(Ingredient ingredient, int quantity)
    {
        var response = await Client.PutAsJsonAsync($"/api/v1/stocks/{ingredient}", new { Quantity = quantity });
        response.EnsureSuccessStatusCode();
    }

    private async Task<Guid> CreateDailyMenuWith(DateOnly date, Guid menuItemId)
    {
        var created = await Client.PostAsJsonAsync("/api/v1/dailymenus", new { Date = date });
        var menu = await created.Content.ReadFromJsonAsync<CreateDailyMenuResponse>();
        var added = await Client.PostAsJsonAsync($"/api/v1/dailymenus/{menu!.Id}/menuitems", new { MenuItemId = menuItemId });
        added.EnsureSuccessStatusCode();
        return menu.Id;
    }

    private async Task<Dictionary<Ingredient, int>> StockInDatabase()
    {
        using var dbScope = CreateDbScope();
        return await dbScope.Db.Stocks.AsNoTracking().ToDictionaryAsync(s => s.Ingredient, s => s.Quantity);
    }

    [Fact]
    public async Task Given_MenuItemsAndPlentyOfStock_When_GetSuggestion_Then_Returns200WithSizeItemsFromTheMenu()
    {
        // Arrange
        await SetStock(Ingredient.Potato, 100_000);
        await SetStock(Ingredient.Rice, 100_000);
        await SetStock(Ingredient.Lettuce, 100_000);
        var fries = await CreateMenuItem("Fries", Ingredient.Potato);
        var rice = await CreateMenuItem("Rice Bowl", Ingredient.Rice);
        var salad = await CreateMenuItem("Salad", Ingredient.Lettuce);

        // Act
        var response = await Client.GetAsync($"{Url}?date={Tomorrow:yyyy-MM-dd}&size=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetDailyMenuSuggestionResponse>();
        body!.Date.Should().Be(Tomorrow);
        body.Size.Should().Be(2);
        body.Items.Should().HaveCount(2);
        body.Items.Select(i => i.MenuItemId).Should().BeSubsetOf(new[] { fries, rice, salad });
        body.Items.Should().OnlyContain(i => i.PredictedPortions >= 0 && i.Reason.Contains("predicted demand"));

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().HaveCount(3);
        db.DailyMenus.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoQueryParameters_When_GetSuggestion_Then_Returns200ForTomorrowWithTheDefaultSize()
    {
        // Arrange
        await CreateMenuItem("Fries", Ingredient.Potato);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetDailyMenuSuggestionResponse>();
        body!.Date.Should().Be(Tomorrow);
        body.Size.Should().Be(DailyMenuSuggestionLimits.DefaultSize);

        using var dbScope = CreateDbScope();
        dbScope.Db.DailyMenus.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AnIngredientOutOfStock_When_GetSuggestion_Then_TheItemThatNeedsItIsNotSuggested()
    {
        // Arrange
        await SetStock(Ingredient.Potato, 0);
        await SetStock(Ingredient.Rice, 100_000);
        var fries = await CreateMenuItem("Fries", Ingredient.Potato);
        var rice = await CreateMenuItem("Rice Bowl", Ingredient.Rice);

        // Act
        var response = await Client.GetAsync($"{Url}?date={Tomorrow:yyyy-MM-dd}&size=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetDailyMenuSuggestionResponse>();
        body!.Items.Select(i => i.MenuItemId).Should().Equal(rice);
        body.Items.Select(i => i.MenuItemId).Should().NotContain(fries);

        var stock = await StockInDatabase();
        stock[Ingredient.Potato].Should().Be(0);
        stock[Ingredient.Rice].Should().Be(100_000);
    }

    [Fact]
    public async Task Given_YesterdaysMenu_When_GetSuggestion_Then_SuggestsAnItemThatWasNotOnIt()
    {
        // Arrange
        await SetStock(Ingredient.Potato, 100_000);
        await SetStock(Ingredient.Rice, 100_000);
        var fries = await CreateMenuItem("Fries", Ingredient.Potato);
        var rice = await CreateMenuItem("Rice Bowl", Ingredient.Rice);
        var yesterdaysMenu = await CreateDailyMenuWith(Tomorrow, fries);
        var date = Tomorrow.AddDays(1);

        // Act
        var response = await Client.GetAsync($"{Url}?date={date:yyyy-MM-dd}&size=1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetDailyMenuSuggestionResponse>();
        body!.Items.Should().ContainSingle();
        body.Items.Single().MenuItemId.Should().Be(rice);
        body.Items.Single().Reason.Should().Contain(DailyMenuSelector.NotOnYesterdaysMenu);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().ContainSingle();
        (await db.DailyMenus.FindAsync(yesterdaysMenu))!.MenuItemIds.Should().Equal(fries);
    }

    [Fact]
    public async Task Given_StockAndMenus_When_GetSuggestion_Then_NeitherTheStockNorTheMenusChange()
    {
        // Arrange
        await SetStock(Ingredient.Potato, 100_000);
        var fries = await CreateMenuItem("Fries", Ingredient.Potato);
        var menu = await CreateDailyMenuWith(Tomorrow, fries);
        var stockBefore = await StockInDatabase();

        // Act
        var response = await Client.GetAsync($"{Url}?date={Tomorrow:yyyy-MM-dd}&size=5");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetDailyMenuSuggestionResponse>();
        body!.Items.Select(i => i.MenuItemId).Should().Equal(fries);

        (await StockInDatabase()).Should().Equal(stockBefore);
        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().ContainSingle();
        (await db.DailyMenus.FindAsync(menu))!.MenuItemIds.Should().Equal(fries);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public async Task Given_SizeOutOfRange_When_GetSuggestion_Then_Returns400AndDatabaseUnchanged(int size)
    {
        // Arrange
        await CreateMenuItem("Fries", Ingredient.Potato);
        var stockBefore = await StockInDatabase();

        // Act
        var response = await Client.GetAsync($"{Url}?date={Tomorrow:yyyy-MM-dd}&size={size}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var message = await response.Content.ReadAsStringAsync();
        message.Should().Contain("Suggestion size must be between 1 and 20");

        (await StockInDatabase()).Should().Equal(stockBefore);
        using var dbScope = CreateDbScope();
        dbScope.Db.DailyMenus.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public async Task Given_DateOutsideTheForecastRange_When_GetSuggestion_Then_Returns400AndDatabaseUnchanged(int daysAhead)
    {
        // Arrange
        await CreateMenuItem("Fries", Ingredient.Potato);
        var date = Tomorrow.AddDays(daysAhead - 1);

        // Act
        var response = await Client.GetAsync($"{Url}?date={date:yyyy-MM-dd}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var message = await response.Content.ReadAsStringAsync();
        message.Should().Contain("Suggestion date must be between");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.DailyMenus.Should().BeEmpty();
        db.MenuItems.Should().ContainSingle();
    }
}
