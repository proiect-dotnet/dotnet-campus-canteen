using System.Globalization;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Offers;

public sealed class LastMinuteOfferPolicyTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid OtherStudent = Guid.NewGuid();

    [Theory]
    [InlineData("12.00", 50, "6.00")]
    [InlineData("9.99", 33, "6.69")]
    [InlineData("0.25", 50, "0.13")]
    [InlineData("10.00", 90, "1.00")]
    public void Given_PriceAndDiscount_When_CalculateOfferPrice_Then_AppliesDiscountRoundedToCents(string original, int discount, string expected)
    {
        var price = LastMinuteOfferPolicy.CalculateOfferPrice(new Price(decimal.Parse(original, CultureInfo.InvariantCulture), Currency.RON), discount);

        price.Should().Be(new Price(decimal.Parse(expected, CultureInfo.InvariantCulture), Currency.RON));
    }

    [Fact]
    public void Given_NullPrice_When_CalculateOfferPrice_Then_Throws()
    {
        var act = () => LastMinuteOfferPolicy.CalculateOfferPrice(null!, 50);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Given_OrderNotNoShow_When_CreateOffers_Then_ReturnsNoOffers()
    {
        var order = OfferTestData.PlacedOrder(Owner, OfferTestData.PickupStart, (Guid.NewGuid(), 1, 10m));

        var offers = LastMinuteOfferPolicy.CreateOffers(order, 50, TimeSpan.FromMinutes(60), TimeZoneInfo.Utc);

        offers.Should().BeEmpty();
    }

    [Fact]
    public void Given_NoShowOrderWithTwoLines_When_CreateOffers_Then_OneOfferPerLineWithRealPriceAndWindow()
    {
        var soup = Guid.NewGuid();
        var burger = Guid.NewGuid();
        var order = OfferTestData.NoShowOrder(Owner, (soup, 1, 8m), (burger, 2, 12.50m));

        var offers = LastMinuteOfferPolicy.CreateOffers(order, 50, TimeSpan.FromMinutes(60), TimeZoneInfo.Utc);

        offers.Should().HaveCount(2);
        offers.Select(o => o.OfferId).Should().BeEquivalentTo(order.Lines.Select(l => l.Id));
        var burgerOffer = offers.Single(o => o.MenuItemId == burger);
        burgerOffer.SourceOrderId.Should().Be(order.Id);
        burgerOffer.OwnerStudentId.Should().Be(Owner);
        burgerOffer.Quantity.Should().Be(2);
        burgerOffer.OriginalPrice.Should().Be(new Price(25.00m, Currency.EUR));
        burgerOffer.OfferPrice.Should().Be(new Price(12.50m, Currency.EUR));
        burgerOffer.AvailableFrom.Should().Be(OfferTestData.NoShowAt);
        burgerOffer.ExpiresAt.Should().Be(OfferTestData.NoShowAt.AddMinutes(60));
    }

    [Fact]
    public void Given_NoShowLateInTheDay_When_CreateOffers_Then_OfferExpiresAtEndOfLocalDay()
    {
        var lateNoShow = new DateTimeOffset(2026, 12, 9, 23, 30, 0, TimeSpan.Zero);
        var order = OfferTestData.NoShowOrder(Owner, lateNoShow, (Guid.NewGuid(), 1, 10m));

        var offer = OfferTestData.SingleOffer(order);

        offer.ExpiresAt.Should().Be(new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Given_LegacyNoShowWithoutTimestamp_When_CreateOffers_Then_UsesPickupWindowEnd()
    {
        var order = OfferTestData.NoShowOrder(Owner, null, (Guid.NewGuid(), 1, 10m));

        var offer = OfferTestData.SingleOffer(order);

        offer.AvailableFrom.Should().Be(new DateTimeOffset(OfferTestData.PickupStart.AddMinutes(15), TimeSpan.Zero));
    }

    [Fact]
    public void Given_NullArguments_When_CreateOffers_Then_Throws()
    {
        var order = OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 10m));

        ((Action)(() => LastMinuteOfferPolicy.CreateOffers(null!, 50, TimeSpan.FromHours(1), TimeZoneInfo.Utc))).Should().Throw<ArgumentNullException>();
        ((Action)(() => LastMinuteOfferPolicy.CreateOffers(order, 50, TimeSpan.FromHours(1), null!))).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Given_OfferOpen_When_AnotherStudentClaims_Then_Succeeds()
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 10m)));

        var result = LastMinuteOfferPolicy.EnsureClaimable(offer, OtherStudent, OfferTestData.NoShowAt.AddMinutes(10));

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Given_OwnerOfTheUncollectedOrder_When_EnsureClaimable_Then_FailsWithOwnOrderNotAllowed()
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 10m)));

        var result = LastMinuteOfferPolicy.EnsureClaimable(offer, Owner, OfferTestData.NoShowAt.AddMinutes(10));

        result.Error!.Code.Should().Be("OfferOwnOrderNotAllowed");
    }

    [Fact]
    public void Given_EmptyStudentId_When_EnsureClaimable_Then_FailsWithInvalidOfferClaim()
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 10m)));

        var result = LastMinuteOfferPolicy.EnsureClaimable(offer, Guid.Empty, OfferTestData.NoShowAt);

        result.Error!.Code.Should().Be("InvalidOfferClaim");
    }

    [Theory]
    [InlineData(60)]
    [InlineData(61)]
    [InlineData(-1)]
    public void Given_TimeOutsideOfferWindow_When_EnsureClaimable_Then_FailsWithExpiredConflict(int minutesAfterNoShow)
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 10m)));

        var result = LastMinuteOfferPolicy.EnsureClaimable(offer, OtherStudent, OfferTestData.NoShowAt.AddMinutes(minutesAfterNoShow));

        result.Error!.Code.Should().Be("OfferExpiredConflict");
    }

    [Fact]
    public void Given_NullOffer_When_EnsureClaimable_Then_Throws()
    {
        var act = () => LastMinuteOfferPolicy.EnsureClaimable(null!, OtherStudent, OfferTestData.NoShowAt);

        act.Should().Throw<ArgumentNullException>();
    }
}
