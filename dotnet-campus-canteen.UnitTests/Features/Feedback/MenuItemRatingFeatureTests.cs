using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.Feedback;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;
using dotnet_campus_canteen.Features.Feedback;
using dotnet_campus_canteen.Features.Feedback.GetMenuItemRatings;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Features.Feedback;

public sealed class MenuItemRatingFeatureTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeOrderRepository _orders = new();
    private readonly FakeOrderFeedbackRepository _feedbacks = new();
    private readonly FakeMenuItemRepository _menuItems = new();

    private MenuItemRatingService CreateService(FeedbackInsightsOptions? options = null, TimeProvider? time = null) =>
        new(_feedbacks, _orders, time ?? new FakeTimeProvider(Now), Options.Create(options ?? new FeedbackInsightsOptions()));

    private GetMenuItemRatingsHandler CreateHandler(FeedbackInsightsOptions? options = null) =>
        new(CreateService(options), _menuItems, NullLogger<GetMenuItemRatingsHandler>.Instance);

    private void Rate(MenuItem item, int count, int score, double daysAgo = 1, string? comment = null)
    {
        for (var i = 0; i < count; i++)
        {
            RatingTestData.AddRating(_orders, _feedbacks, item.Id, score, Now.AddDays(-daysAgo).AddMinutes(-i), comment);
        }
    }

    // ---- GET /api/v2/kitchen/feedback/menuitems ----

    [Fact]
    public async Task Given_RatedAndUnratedDishes_When_Handling_Then_ListsEveryDishWithEnoughRatingsFirstByScore()
    {
        // Arrange
        var good = RatingTestData.AMenuItem(1, "Ciorbă");
        var bad = RatingTestData.AMenuItem(2, "Paste");
        var few = RatingTestData.AMenuItem(3, "Salată");
        var none = RatingTestData.AMenuItem(4, "Orez");
        _menuItems.Items.AddRange([none, few, bad, good]);
        Rate(good, 5, 5);
        Rate(bad, 6, 1, comment: "rece");
        Rate(few, 2, 5);

        // Act
        var result = await CreateHandler().HandleAsync(new GetMenuItemRatingsQuery());

        // Assert
        result.IsSuccess.Should().BeTrue();
        var body = result.Value;
        body.MinRatings.Should().Be(5);
        body.PriorMean.Should().Be(3.5);
        body.TrendWindowDays.Should().Be(14);
        body.TotalRatings.Should().Be(13);
        body.Items.Select(i => i.Name).Should().Equal("Ciorbă", "Paste", "Salată", "Orez");
        body.Items[0].SmoothedRating.Should().Be(4.3); // (17.5 + 25) / 10 = 4.25 -> 4.3
        body.Items[1].SmoothedRating.Should().Be(2.1); // (17.5 + 6) / 11 = 2.136 -> 2.1
        body.Items[1].Distribution.Should().Equal(6, 0, 0, 0, 0);
        body.Items[1].RecentComments.Should().HaveCount(3).And.OnlyContain(c => c.Comment == "rece" && c.Score == 1);
        body.Items[2].Should().Match<MenuItemRatingDto>(i => !i.EnoughRatings && i.SmoothedRating == null && i.RatingCount == 2);
        body.Items[3].Should().BeEquivalentTo(new MenuItemRatingDto(none.Id, "Orez", 0, null, false, [0, 0, 0, 0, 0], null, []));
    }

    [Fact]
    public async Task Given_ATrend_When_Handling_Then_ItIsMappedToTheResponse()
    {
        // Arrange
        var item = RatingTestData.AMenuItem(1);
        _menuItems.Items.Add(item);
        Rate(item, 3, 2, daysAgo: 1);
        Rate(item, 3, 5, daysAgo: 20);

        // Act
        var result = await CreateHandler().HandleAsync(new GetMenuItemRatingsQuery());

        // Assert
        var trend = result.Value.Items.Single().Trend!;
        trend.Should().Be(new RatingTrendDto(2, 3, 5, 3, RatingTrendDirection.Down));
        (trend.RecentAverage, trend.RecentCount, trend.PreviousAverage, trend.PreviousCount, trend.Direction)
            .Should().Be((2d, 3, 5d, 3, RatingTrendDirection.Down));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(10, 6)]
    public async Task Given_AValidCommentsLimit_When_Handling_Then_ReturnsAtMostThatManyComments(int limit, int expected)
    {
        // Arrange
        var item = RatingTestData.AMenuItem(1);
        _menuItems.Items.Add(item);
        Rate(item, 6, 3, comment: "ok");

        // Act
        var result = await CreateHandler().HandleAsync(new GetMenuItemRatingsQuery(limit));

        // Assert
        result.Value.Items.Single().RecentComments.Should().HaveCount(expected);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public async Task Given_AnInvalidCommentsLimit_When_Handling_Then_ReturnsInvalidCommentsLimit(int limit)
    {
        // Act
        var result = await CreateHandler().HandleAsync(new GetMenuItemRatingsQuery(limit));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidCommentsLimit");
    }

    [Fact]
    public async Task Given_NoFeedbackAndNoDishes_When_Handling_Then_ReturnsAnEmptySummary()
    {
        // Act
        var result = await CreateHandler().HandleAsync(new GetMenuItemRatingsQuery());

        // Assert
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalRatings.Should().Be(0);
    }

    [Fact]
    public async Task Given_ConfiguredOptions_When_Handling_Then_TheyAreUsedAndInvalidOnesFallBack()
    {
        // Arrange
        var item = RatingTestData.AMenuItem(1);
        _menuItems.Items.Add(item);
        Rate(item, 2, 5, comment: "bun");
        var options = new FeedbackInsightsOptions { MinRatings = 2, PriorWeight = 0, CommentsPerItem = 99 };

        // Act
        var result = await CreateHandler(options).HandleAsync(new GetMenuItemRatingsQuery());

        // Assert
        result.Value.MinRatings.Should().Be(2);
        result.Value.Items.Single().SmoothedRating.Should().Be(5);
        result.Value.Items.Single().RecentComments.Should().HaveCount(2); // 99 -> default 3, only 2 exist
    }

    [Fact]
    public async Task Given_ALocalTimeZoneFarFromUtc_When_ComputingTheTrend_Then_TheResultIsTheSameAsInUtc()
    {
        // Arrange: ratings close to the window borders; the windows are UTC instants.
        var item = RatingTestData.AMenuItem(1);
        Rate(item, 3, 1, daysAgo: 13.9);
        Rate(item, 3, 5, daysAgo: 14.1);
        var utc = CreateService(time: new ZonedFakeTimeProvider(Now, TimeSpan.Zero));
        var plus14 = CreateService(time: new ZonedFakeTimeProvider(Now, TimeSpan.FromHours(14)));
        var minus12 = CreateService(time: new ZonedFakeTimeProvider(Now, TimeSpan.FromHours(-12)));

        // Act
        var expected = (await utc.GetInsightsAsync())[item.Id];
        var east = (await plus14.GetInsightsAsync())[item.Id];
        var west = (await minus12.GetInsightsAsync())[item.Id];

        // Assert
        expected.Trend!.Direction.Should().Be(RatingTrendDirection.Down);
        east.Should().BeEquivalentTo(expected);
        west.Should().BeEquivalentTo(expected);
    }

    // ---- Optional fields in the menu responses ----

    [Fact]
    public async Task Given_MenuItems_When_AddingRatings_Then_OnlyTheTwoOptionalFieldsChange()
    {
        // Arrange
        var rated = RatingTestData.AMenuItem(1);
        var few = RatingTestData.AMenuItem(2);
        Rate(rated, 5, 5);
        Rate(few, 1, 1);
        var items = new List<GetMenuItemsResponse>
        {
            new(rated.Id, 10m, Currency.RON, "A", "img", AverageRating: 5, RatingCount: 5),
            new(few.Id, 10m, Currency.RON, "B", "img", AverageRating: 1, RatingCount: 1),
            new(Guid.NewGuid(), 10m, Currency.RON, "C", "img"),
        };

        // Act
        var result = await CreateService().AddRatingsAsync(items);

        // Assert
        result[0].Should().Be(items[0] with { SmoothedRating = 4.3, EnoughRatings = true });
        result[1].Should().Be(items[1] with { SmoothedRating = null, EnoughRatings = false });
        result[2].Should().Be(items[2] with { SmoothedRating = null, EnoughRatings = false });
    }

    [Fact]
    public async Task Given_NoMenuItems_When_AddingRatings_Then_ReturnsTheSameEmptyList()
    {
        // Arrange
        var items = new List<GetMenuItemsResponse>();

        // Act
        var result = await CreateService().AddRatingsAsync(items);

        // Assert
        result.Should().BeSameAs(items);
    }

    [Fact]
    public async Task Given_TheRatingService_When_GettingMenuItems_Then_TheOptionalFieldsAreFilled()
    {
        // Arrange
        var item = RatingTestData.AMenuItem(1);
        _menuItems.Items.Add(item);
        Rate(item, 5, 5);
        var handler = new GetMenuItemsHandler(_menuItems, new FakeStockRepository(), NullLogger<GetMenuItemsHandler>.Instance, _orders, _feedbacks, CreateService());

        // Act
        var result = await handler.HandleAsync(new GetMenuItemsQuery(null));

        // Assert
        result.Value.Single().Should().Match<GetMenuItemsResponse>(r =>
            r.AverageRating == 5 && r.RatingCount == 5 && r.SmoothedRating == 4.3 && r.EnoughRatings == true);
    }

    [Fact]
    public async Task Given_NoRatingService_When_GettingMenuItems_Then_TheOptionalFieldsStayNull()
    {
        // Arrange
        var item = RatingTestData.AMenuItem(1);
        _menuItems.Items.Add(item);
        Rate(item, 5, 5);
        var handler = new GetMenuItemsHandler(_menuItems, new FakeStockRepository(), NullLogger<GetMenuItemsHandler>.Instance, _orders, _feedbacks);

        // Act
        var result = await handler.HandleAsync(new GetMenuItemsQuery(null));

        // Assert
        result.Value.Single().SmoothedRating.Should().BeNull();
        result.Value.Single().EnoughRatings.Should().BeNull();
    }

    [Fact]
    public async Task Given_TheRatingService_When_GettingTheDailyMenu_Then_ItsItemsHaveTheOptionalFields()
    {
        // Arrange
        var item = RatingTestData.AMenuItem(1);
        _menuItems.Items.Add(item);
        Rate(item, 5, 1);
        var date = DateOnly.FromDateTime(DateTime.Today).AddDays(1);
        var menus = new FakeDailyMenuRepository();
        var menu = DailyMenu.Create(Guid.NewGuid(), date, date).Value;
        menu.AddMenuItem(item.Id);
        await menus.AddAsync(menu);
        var handler = new GetDailyMenuByDateHandler(menus, NullLogger<GetDailyMenuByDateHandler>.Instance, _menuItems, _orders, _feedbacks, CreateService());

        // Act
        var result = await handler.HandleAsync(new GetDailyMenuByDateQuery(date));

        // Assert
        result.Value.Items!.Single().SmoothedRating.Should().Be(2.3); // (17.5 + 5) / 10 = 2.25 -> 2.3
        result.Value.Items!.Single().EnoughRatings.Should().BeTrue();
    }

    // ---- Menu suggestion ----

    [Fact]
    public async Task Given_TheRatingServiceButNoFeedback_When_Suggesting_Then_NoRatingsArePassedToTheSuggester()
    {
        // Arrange
        var suggester = new FakeDailyMenuSuggester();
        var handler = SuggestionHandler(suggester, CreateService());

        // Act
        await handler.HandleAsync(new GetDailyMenuSuggestionQuery(null, null));

        // Assert
        suggester.LastInput!.Ratings.Should().BeNull();
    }

    [Fact]
    public async Task Given_EnoughRatings_When_Suggesting_Then_TheirAdjustmentsArePassedToTheSuggester()
    {
        // Arrange
        var rated = RatingTestData.AMenuItem(1);
        var few = RatingTestData.AMenuItem(2);
        _menuItems.Items.AddRange([rated, few]);
        Rate(rated, 5, 1);
        Rate(few, 2, 1);
        var suggester = new FakeDailyMenuSuggester();

        // Act
        await SuggestionHandler(suggester, CreateService()).HandleAsync(new GetDailyMenuSuggestionQuery(null, null));

        // Assert
        suggester.LastInput!.Ratings.Should().ContainSingle()
            .Which.Should().Be(new KeyValuePair<Guid, dotnet_campus_canteen.Domain.MenuSuggestions.MenuItemRatingAdjustment>(
                rated.Id, dotnet_campus_canteen.Domain.MenuSuggestions.MenuItemRatingAdjustment.From(2.25, FeedbackInsightsSettings.Default)));
    }

    [Fact]
    public async Task Given_NoRatingService_When_Suggesting_Then_NoRatingsArePassedToTheSuggester()
    {
        // Arrange
        var suggester = new FakeDailyMenuSuggester();

        // Act
        await SuggestionHandler(suggester, null).HandleAsync(new GetDailyMenuSuggestionQuery(null, null));

        // Assert
        suggester.LastInput!.Ratings.Should().BeNull();
    }

    private GetDailyMenuSuggestionHandler SuggestionHandler(FakeDailyMenuSuggester suggester, IMenuItemRatingService? service) =>
        new(_menuItems, new FakeDailyMenuRepository(), new FakeStockRepository(), suggester,
            new FakeTimeProvider(new DateTimeOffset(DateOnly.FromDateTime(DateTime.Today).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero)),
            NullLogger<GetDailyMenuSuggestionHandler>.Instance, service);
}
