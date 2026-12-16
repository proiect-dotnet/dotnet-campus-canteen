using dotnet_campus_canteen.Domain.Offers;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Offers;

public sealed class OfferClaimTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Claimer = Guid.NewGuid();
    private static readonly Guid OrderId = Guid.NewGuid();

    [Fact]
    public void Given_OpenOffer_When_Create_Then_ReservedClaimCopiesOfferData()
    {
        var menuItem = Guid.NewGuid();
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (menuItem, 2, 7.50m)));
        var claimedAt = OfferTestData.NoShowAt.AddMinutes(5);
        var id = Guid.NewGuid();

        var result = OfferClaim.Create(id, offer, Claimer, OrderId, claimedAt);

        result.IsSuccess.Should().BeTrue();
        var claim = result.Value;
        claim.Id.Should().Be(id);
        claim.SourceOrderId.Should().Be(offer.SourceOrderId);
        claim.SourceLineId.Should().Be(offer.OfferId);
        claim.MenuItemId.Should().Be(menuItem);
        claim.Quantity.Should().Be(2);
        claim.ClaimedByStudentId.Should().Be(Claimer);
        claim.OrderId.Should().Be(OrderId);
        claim.OriginalPrice.Should().Be(15.00m);
        claim.OfferPrice.Should().Be(7.50m);
        claim.Currency.Should().Be(Currency.EUR);
        claim.ClaimedAt.Should().Be(claimedAt);
        claim.Status.Should().Be(OfferClaimStatus.Reserved);
        claim.PickedUpAt.Should().BeNull();
        claim.Version.Should().Be(0);
    }

    [Fact]
    public void Given_NullOffer_When_Create_Then_FailsWithInvalidOfferClaim()
    {
        var result = OfferClaim.Create(Guid.NewGuid(), null!, Claimer, OrderId, OfferTestData.NoShowAt);

        result.Error!.Code.Should().Be("InvalidOfferClaim");
    }

    [Fact]
    public void Given_EmptyId_When_Create_Then_FailsWithInvalidOfferClaim()
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 5m)));

        var result = OfferClaim.Create(Guid.Empty, offer, Claimer, OrderId, OfferTestData.NoShowAt);

        result.Error!.Code.Should().Be("InvalidOfferClaim");
    }

    [Fact]
    public void Given_EmptyOrderId_When_Create_Then_FailsWithInvalidOfferClaim()
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 5m)));

        var result = OfferClaim.Create(Guid.NewGuid(), offer, Claimer, Guid.Empty, OfferTestData.NoShowAt);

        result.Error!.Code.Should().Be("InvalidOfferClaim");
    }

    [Fact]
    public void Given_OwnerClaims_When_Create_Then_FailsWithPolicyError()
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 5m)));

        var result = OfferClaim.Create(Guid.NewGuid(), offer, Owner, OrderId, OfferTestData.NoShowAt);

        result.Error!.Code.Should().Be("OfferOwnOrderNotAllowed");
    }

    [Fact]
    public void Given_ReservedClaim_When_MarkPickedUp_Then_StatusPickedUpWithTimestamp()
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 5m)));
        var claim = OfferClaim.Create(Guid.NewGuid(), offer, Claimer, OrderId, OfferTestData.NoShowAt).Value;
        var at = OfferTestData.NoShowAt.AddMinutes(20);

        var result = claim.MarkPickedUp(at);

        result.IsSuccess.Should().BeTrue();
        claim.Status.Should().Be(OfferClaimStatus.PickedUp);
        claim.PickedUpAt.Should().Be(at);
    }

    [Fact]
    public void Given_PickedUpClaim_When_MarkPickedUpAgain_Then_FailsWithPickupConflict()
    {
        var offer = OfferTestData.SingleOffer(OfferTestData.NoShowOrder(Owner, (Guid.NewGuid(), 1, 5m)));
        var claim = OfferClaim.Create(Guid.NewGuid(), offer, Claimer, OrderId, OfferTestData.NoShowAt).Value;
        claim.MarkPickedUp(OfferTestData.NoShowAt.AddMinutes(1));

        var result = claim.MarkPickedUp(OfferTestData.NoShowAt.AddMinutes(2));

        result.Error!.Code.Should().Be("OfferClaimPickupConflict");
    }
}
