using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuSuggestions;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Features.DailyMenus;

public sealed class GetDailyMenuSuggestionHandlerTests
{
    // DailyMenu.Create rejects past dates using the real clock, so the fake clock starts from the real today.
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);
    private static readonly DateOnly Tomorrow = Today.AddDays(1);

    private readonly FakeMenuItemRepository _menuItems = new();
    private readonly FakeDailyMenuRepository _dailyMenus = new();
    private readonly FakeStockRepository _stock = new();
    private readonly FakeDailyMenuSuggester _suggester = new();

    private GetDailyMenuSuggestionHandler CreateHandler() =>
        new(_menuItems, _dailyMenus, _stock, _suggester,
            new FakeTimeProvider(new DateTimeOffset(Today.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero)),
            NullLogger<GetDailyMenuSuggestionHandler>.Instance);

    private static MenuItem AMenuItem(int number) =>
        MenuItem.Create(Guid.Parse($"00000000-0000-0000-0000-{number:D12}"), new Price(5m, Currency.EUR), $"Item {number}", ingredients: [Ingredient.Rice]).Value;

    [Fact]
    public async Task Given_NoDateAndNoSize_When_Handling_Then_SuggestsTheDefaultSizeForTomorrow()
    {
        // Arrange
        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync(new GetDailyMenuSuggestionQuery(null, null));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Date.Should().Be(Tomorrow);
        result.Value.Size.Should().Be(DailyMenuSuggestionLimits.DefaultSize);
        _suggester.LastInput!.DaysAhead.Should().Be(1);
        _suggester.LastInput.Size.Should().Be(5);
    }

    [Fact]
    public async Task Given_DateAndSize_When_Handling_Then_PassesTheDaysAheadSizeAndMenuItemsToTheSuggester()
    {
        // Arrange
        _menuItems.Items.AddRange([AMenuItem(1), AMenuItem(2)]);
        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync(new GetDailyMenuSuggestionQuery(Today.AddDays(3), 2));

        // Assert
        result.IsSuccess.Should().BeTrue();
        _suggester.LastInput!.Date.Should().Be(Today.AddDays(3));
        _suggester.LastInput.DaysAhead.Should().Be(3);
        _suggester.LastInput.Size.Should().Be(2);
        _suggester.LastInput.MenuItems.Should().BeEquivalentTo(_menuItems.Items);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(21)]
    public async Task Given_SizeOutOfRange_When_Handling_Then_ReturnsInvalidSuggestionSizeWithoutSuggesting(int size)
    {
        // Arrange
        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync(new GetDailyMenuSuggestionQuery(null, size));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidSuggestionSize");
        _suggester.CallCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(15)]
    public async Task Given_DateOutsideTheForecastRange_When_Handling_Then_ReturnsInvalidSuggestionDateWithoutSuggesting(int daysAhead)
    {
        // Arrange
        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync(new GetDailyMenuSuggestionQuery(Today.AddDays(daysAhead), 5));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidSuggestionDate");
        _suggester.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_AMenuForThePreviousDay_When_Handling_Then_PassesItsItemsForVariety()
    {
        // Arrange
        var yesterdayOfTarget = DailyMenu.Create(Guid.NewGuid(), Tomorrow, Tomorrow).Value;
        yesterdayOfTarget.AddMenuItem(AMenuItem(1).Id);
        _dailyMenus.Menus.Add(yesterdayOfTarget);
        var handler = CreateHandler();

        // Act
        await handler.HandleAsync(new GetDailyMenuSuggestionQuery(Today.AddDays(2), 5));

        // Assert
        _suggester.LastInput!.PreviousDayMenuItemIds.Should().Equal(AMenuItem(1).Id);
    }

    [Fact]
    public async Task Given_NoMenuForThePreviousDay_When_Handling_Then_PassesAnEmptyPreviousMenu()
    {
        // Arrange
        var handler = CreateHandler();

        // Act
        await handler.HandleAsync(new GetDailyMenuSuggestionQuery(Today.AddDays(2), 5));

        // Assert
        _suggester.LastInput!.PreviousDayMenuItemIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ASuggestion_When_Handling_Then_MapsEveryItemToTheResponse()
    {
        // Arrange
        var item = AMenuItem(1);
        _suggester.Items.Add(new SuggestedMenuItem(item.Id, item.Name, 42, DailyMenuSelector.HighDemand));
        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync(new GetDailyMenuSuggestionQuery(Tomorrow, 1));

        // Assert
        result.Value.Should().BeEquivalentTo(new GetDailyMenuSuggestionResponse(
            Tomorrow, 1, [new SuggestedMenuItemDto(item.Id, item.Name, 42, DailyMenuSelector.HighDemand)]));
    }

    [Fact]
    public async Task Given_StockAndMenus_When_Handling_Then_PassesTheStockAndChangesNeitherStockNorMenus()
    {
        // Arrange
        _stock.SetStock(Ingredient.Rice, 7);
        var menu = DailyMenu.Create(Guid.NewGuid(), Tomorrow, Tomorrow).Value;
        menu.AddMenuItem(AMenuItem(1).Id);
        _dailyMenus.Menus.Add(menu);
        _menuItems.Items.Add(AMenuItem(1));
        var handler = CreateHandler();

        // Act
        await handler.HandleAsync(new GetDailyMenuSuggestionQuery(Tomorrow, 5));

        // Assert
        _suggester.LastInput!.Stock.Should().Equal(new Dictionary<Ingredient, int> { [Ingredient.Rice] = 7 });
        (await _stock.GetAllStocksAsync()).Should().Equal(new Dictionary<Ingredient, int> { [Ingredient.Rice] = 7 });
        _dailyMenus.Menus.Should().ContainSingle().Which.MenuItemIds.Should().Equal(AMenuItem(1).Id);
        _menuItems.Items.Should().ContainSingle();
    }
}
