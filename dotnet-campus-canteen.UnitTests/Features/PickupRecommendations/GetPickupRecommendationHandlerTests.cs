using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.PickupRecommendations.GetPickupRecommendation;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Features.PickupRecommendations;

public sealed class GetPickupRecommendationHandlerTests
{
    private static readonly DateOnly Day = new(2026, 12, 9);
    private static readonly DateTime DayStart = Day.ToDateTime(TimeOnly.MinValue);

    private readonly FakeOrderRepository _orders = new();
    private readonly FakeMenuItemRepository _menuItems = new();
    private readonly FakeReadyTimeEstimator _estimator = new() { Result = new ReadyTimeEstimate(8, 12) };
    private readonly MenuItem _burger = MenuItem.Create(Guid.NewGuid(), new Price(12m, Currency.EUR), "Burger", ingredients: [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]).Value;

    public GetPickupRecommendationHandlerTests()
    {
        _menuItems.Items.Add(_burger);
    }

    private GetPickupRecommendationHandler Handler(DateTime localNow, int? maxPerWindow = null)
    {
        var provider = new FakeTimeProvider(new DateTimeOffset(localNow, TimeSpan.Zero));
        return new(_orders, _menuItems, _estimator, provider,
            NullLogger<GetPickupRecommendationHandler>.Instance,
            maxPerWindow is null ? null : TestOptionsSnapshot<PickupWindowOptions>.Create(new PickupWindowOptions { MaxOrdersPerWindow = maxPerWindow.Value }),
            clock: TestCanteenClock.Over(provider));
    }

    private void Book(int hour, int minute, int count, OrderStatus? status = null)
    {
        var start = DayStart.AddHours(hour).AddMinutes(minute);
        for (var i = 0; i < count; i++)
        {
            var line = OrderLine.Create(Guid.NewGuid(), _burger.Id, 1, _burger.Price).Value;
            var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), PickupWindow.Create(start, start.AddMinutes(15)).Value, [line]).Value;
            if (status == OrderStatus.Cooking)
            {
                order.MarkCooking();
            }
            else if (status == OrderStatus.Cancelled)
            {
                order.Cancel();
            }

            _orders.Orders.Add(order);
        }
    }

    [Fact]
    public async Task Given_TooManyPortions_When_Recommend_Then_InvalidRecommendationRequest()
    {
        var ids = Enumerable.Repeat(_burger.Id, GetPickupRecommendationHandler.MaxCartPortions + 1).ToList();

        var result = await Handler(DayStart.AddHours(9)).HandleAsync(new GetPickupRecommendationQuery(Day, ids));

        result.Error!.Code.Should().Be("InvalidRecommendationRequest");
    }

    [Fact]
    public async Task Given_UnknownMenuItem_When_Recommend_Then_MenuItemNotFound()
    {
        var result = await Handler(DayStart.AddHours(9)).HandleAsync(new GetPickupRecommendationQuery(Day, [_burger.Id, Guid.NewGuid()]));

        result.Error!.Code.Should().Be("MenuItemNotFound");
    }

    [Fact]
    public async Task Given_EmptyCart_When_Recommend_Then_EstimatesOneSimpleDishAndRecommendsFirstEmptyWindow()
    {
        Book(11, 0, 2);
        Book(11, 15, 1);
        Book(11, 30, 4, OrderStatus.Cancelled);

        var result = await Handler(DayStart.AddHours(9)).HandleAsync(new GetPickupRecommendationQuery(Day, []));

        _estimator.LastInput.Should().Be(new ReadyTimeInput(1, 0, 0, 9));
        result.Value.Windows.Should().HaveCount(16);
        result.Value.Windows[0].BookedCount.Should().Be(2);
        result.Value.Windows[0].LoadPercent.Should().Be(10);
        result.Value.Recommended!.WindowStart.Should().Be(DayStart.AddHours(11).AddMinutes(30));
        result.Value.Reason.Should().Be("Cel mai liniștit: 11:30, nicio comandă programată");
        result.Value.EstimatedPreparationMinutes.Should().Be(12);
        result.Value.EarliestReadyAt.Should().Be(DayStart.AddHours(9).AddMinutes(12));
    }

    [Fact]
    public async Task Given_CartAndCookingQueue_When_Recommend_Then_EstimatorGetsPortionsIngredientsQueueAndHour()
    {
        Book(10, 0, 3, OrderStatus.Cooking);

        await Handler(DayStart.AddHours(9)).HandleAsync(new GetPickupRecommendationQuery(Day, [_burger.Id, _burger.Id]));

        _estimator.LastInput.Should().Be(new ReadyTimeInput(2, 6, 3, 9));
    }

    [Fact]
    public async Task Given_LongPreparation_When_Recommend_Then_WindowsBeforeReadyTimeAreNotRecommended()
    {
        _estimator.Result = new ReadyTimeEstimate(30, 40);
        for (var minute = 0; minute < 240; minute += 15)
        {
            Book(11 + minute / 60, minute % 60, 5);
        }

        var now = DayStart.AddHours(11).AddMinutes(5);

        var result = await Handler(now).HandleAsync(new GetPickupRecommendationQuery(Day, [_burger.Id]));

        result.Value.Windows[0].UnavailableReason.Should().Be("Past");
        result.Value.Windows[1].UnavailableReason.Should().Be("NotReadyInTime");
        result.Value.Windows[2].UnavailableReason.Should().Be("NotReadyInTime");
        result.Value.Windows[3].IsAvailable.Should().BeTrue();
        result.Value.Recommended!.WindowStart.Should().Be(DayStart.AddHours(11).AddMinutes(45));
    }

    [Fact]
    public async Task Given_ConfiguredCapacity_When_Recommend_Then_FullWindowsAreSkipped()
    {
        Book(11, 0, 15);

        var result = await Handler(DayStart.AddHours(9), maxPerWindow: 15).HandleAsync(new GetPickupRecommendationQuery(Day, []));

        result.Value.Windows[0].IsFull.Should().BeTrue();
        result.Value.Windows[0].MaxCapacity.Should().Be(15);
        result.Value.Windows[0].UnavailableReason.Should().Be("Full");
        result.Value.Recommended!.WindowStart.Should().Be(DayStart.AddHours(11).AddMinutes(15));
    }

    [Fact]
    public async Task Given_DayAlreadyOver_When_Recommend_Then_NoRecommendation()
    {
        var result = await Handler(DayStart.AddHours(18)).HandleAsync(new GetPickupRecommendationQuery(Day, []));

        result.Value.Recommended.Should().BeNull();
        result.Value.Windows.Should().OnlyContain(w => !w.IsAvailable && !w.IsRecommended);
        result.Value.Reason.Should().Be("Nu mai sunt intervale de ridicare în această zi.");
    }

    private sealed class NullValueOptions : IOptionsSnapshot<PickupWindowOptions>
    {
        public PickupWindowOptions Value => null!;
        public PickupWindowOptions Get(string? name) => null!;
    }

    [Fact]
    public async Task Given_OptionsWithoutValue_When_Recommend_Then_DefaultCapacityIsUsed()
    {
        var provider = new FakeTimeProvider(new DateTimeOffset(DayStart.AddHours(9), TimeSpan.Zero));
        var handler = new GetPickupRecommendationHandler(_orders, _menuItems, _estimator, provider,
            NullLogger<GetPickupRecommendationHandler>.Instance, new NullValueOptions(), clock: TestCanteenClock.Over(provider));

        var result = await handler.HandleAsync(new GetPickupRecommendationQuery(Day, []));

        result.Value.Windows.Should().OnlyContain(w => w.MaxCapacity == PickupWindowAvailabilityService.DefaultMaxOrdersPerWindow);
    }
}
