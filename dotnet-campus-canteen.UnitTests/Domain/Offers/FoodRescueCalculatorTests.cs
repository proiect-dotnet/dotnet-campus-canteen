using dotnet_campus_canteen.Domain.Offers;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Offers;

public sealed class FoodRescueCalculatorTests
{
    private static readonly DateOnly Day = DateOnly.FromDateTime(OfferTestData.PickupStart);

    [Fact]
    public void Given_NoShowOrdersAndClaims_When_Summarize_Then_CountsSavedPickedUpAndWastedPortions()
    {
        var soup = Guid.NewGuid();
        var burger = Guid.NewGuid();
        var noShow = OfferTestData.NoShowOrder(Guid.NewGuid(), (soup, 1, 8m), (burger, 2, 12m));
        var otherNoShow = OfferTestData.NoShowOrder(Guid.NewGuid(), (soup, 1, 8m));
        var pickedUp = OfferTestData.PlacedOrder(Guid.NewGuid(), OfferTestData.PickupStart, (soup, 3, 8m));
        pickedUp.MarkPickedUp();

        var offers = LastMinuteOfferPolicy.CreateOffers(noShow, 50, TimeSpan.FromHours(1), TimeZoneInfo.Utc);
        var burgerClaim = OfferClaim.Create(Guid.NewGuid(), offers.Single(o => o.MenuItemId == burger), Guid.NewGuid(), Guid.NewGuid(), OfferTestData.NoShowAt).Value;
        var soupClaim = OfferClaim.Create(Guid.NewGuid(), offers.Single(o => o.MenuItemId == soup), Guid.NewGuid(), Guid.NewGuid(), OfferTestData.NoShowAt).Value;
        soupClaim.MarkPickedUp(OfferTestData.NoShowAt.AddMinutes(5));

        var summary = FoodRescueCalculator.Summarize(Day, [noShow, otherNoShow, pickedUp], [burgerClaim, soupClaim]);

        summary.Should().Be(new FoodRescueSummary(Day, NoShowPortions: 4, SavedPortions: 3, PickedUpPortions: 1, WastedPortions: 1, SavedPercent: 75));
    }

    [Fact]
    public void Given_NoNoShowsOnThatDay_When_Summarize_Then_AllZero()
    {
        var noShowOtherDay = OfferTestData.NoShowOrder(Guid.NewGuid(), (Guid.NewGuid(), 2, 8m));

        var summary = FoodRescueCalculator.Summarize(Day.AddDays(1), [noShowOtherDay], []);

        summary.Should().Be(new FoodRescueSummary(Day.AddDays(1), 0, 0, 0, 0, 0));
    }

    [Fact]
    public void Given_ClaimOfOrderNotInTheDay_When_Summarize_Then_ClaimIsIgnored()
    {
        var noShow = OfferTestData.NoShowOrder(Guid.NewGuid(), (Guid.NewGuid(), 1, 8m));
        var otherOrder = OfferTestData.NoShowOrder(Guid.NewGuid(), (Guid.NewGuid(), 5, 8m));
        var otherClaim = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(otherOrder), Guid.NewGuid(), Guid.NewGuid(), OfferTestData.NoShowAt).Value;

        var summary = FoodRescueCalculator.Summarize(Day, [noShow], [otherClaim]);

        summary.SavedPortions.Should().Be(0);
        summary.WastedPortions.Should().Be(1);
    }

    [Fact]
    public void Given_NullArguments_When_Summarize_Then_Throws()
    {
        ((Action)(() => FoodRescueCalculator.Summarize(Day, null!, []))).Should().Throw<ArgumentNullException>();
        ((Action)(() => FoodRescueCalculator.Summarize(Day, [], null!))).Should().Throw<ArgumentNullException>();
    }
}
