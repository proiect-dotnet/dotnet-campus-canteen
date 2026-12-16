using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Offers;
using dotnet_campus_canteen.Features.Offers.ClaimOffer;
using dotnet_campus_canteen.Features.Offers.GetFoodRescueSummary;
using dotnet_campus_canteen.Features.Offers.GetKitchenOfferClaims;
using dotnet_campus_canteen.Features.Offers.GetMyOfferClaims;
using dotnet_campus_canteen.Features.Offers.GetMyOffers;
using dotnet_campus_canteen.Features.Offers.MarkOfferClaimPickedUp;
using dotnet_campus_canteen.Tests.Domain.Offers;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Features.Offers;

public sealed class OfferHandlersTests
{
    private const string ClaimerUser = "claimer";
    private const string OwnerUser = "owner";

    private readonly FakeStudentAccountRepository _accounts = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeOfferClaimRepository _claims = new();
    private readonly FakeMenuItemRepository _menuItems = new();
    private readonly FakeTimeProvider _clock = new(OfferTestData.NoShowAt.AddMinutes(10));

    private readonly Student _owner;
    private readonly Student _claimer;
    private readonly MenuItem _burger;

    public OfferHandlersTests()
    {
        _owner = AddStudent(OwnerUser, "Ana");
        _claimer = AddStudent(ClaimerUser, "Ion");
        _burger = MenuItem.Create(Guid.NewGuid(), new Price(12m, Currency.EUR), "Burger", ingredients: [Ingredient.Bun, Ingredient.BeefPatty]).Value;
        _menuItems.Items.Add(_burger);
    }

    private Student AddStudent(string userId, string firstName, IReadOnlyCollection<Allergen>? allergies = null)
    {
        var student = Student.Create(Guid.NewGuid(), firstName, "Pop", $"07{Random.Shared.Next(10000000, 99999999)}", allergies).Value;
        _students.Students.Add(student);
        _accounts.Link(userId, student.Id);
        return student;
    }

    private Order AddNoShow(Guid studentId, Guid menuItemId, int quantity = 1)
    {
        var order = OfferTestData.NoShowOrder(studentId, (menuItemId, quantity, 12m));
        _orders.Orders.Add(order);
        return order;
    }

    private static IOptionsSnapshot<LastMinuteOfferOptions> Options(int discount = 50, int minutes = 60) =>
        TestOptionsSnapshot<LastMinuteOfferOptions>.Create(new LastMinuteOfferOptions { DiscountPercent = discount, OfferDurationMinutes = minutes });

    private GetMyOffersHandler OffersHandler(IOptionsSnapshot<LastMinuteOfferOptions>? options = null) =>
        new(_accounts, _orders, _claims, _menuItems, _clock, NullLogger<GetMyOffersHandler>.Instance, options);

    private ClaimOfferHandler ClaimHandler(IOptionsSnapshot<LastMinuteOfferOptions>? options = null) =>
        new(_accounts, _students, _orders, _claims, _menuItems, _clock, NullLogger<ClaimOfferHandler>.Instance, options ?? Options());

    // ---- GetMyOffers

    [Fact]
    public async Task Given_AccountWithoutProfile_When_GetMyOffers_Then_StudentProfileNotFound()
    {
        var result = await OffersHandler().HandleAsync(new GetMyOffersQuery("nobody"));

        result.Error!.Code.Should().Be("StudentProfileNotFound");
    }

    [Fact]
    public async Task Given_NoShowOfAnotherStudent_When_GetMyOffers_Then_ReturnsDiscountedOffer()
    {
        var order = AddNoShow(_owner.Id, _burger.Id, quantity: 2);

        var result = await OffersHandler(Options(discount: 40)).HandleAsync(new GetMyOffersQuery(ClaimerUser));

        var offer = result.Value.Should().ContainSingle().Subject;
        offer.OfferId.Should().Be(order.Lines[0].Id);
        offer.MenuItemName.Should().Be("Burger");
        offer.ImgUrl.Should().BeNull();
        offer.Quantity.Should().Be(2);
        offer.OriginalPrice.Should().Be(24m);
        offer.OfferPrice.Should().Be(14.40m);
        offer.DiscountPercent.Should().Be(40);
        offer.Allergens.Should().Contain(Allergen.Gluten);
        offer.ExpiresAt.Should().Be(OfferTestData.NoShowAt.AddMinutes(60));
    }

    [Fact]
    public async Task Given_OwnClaimedExpiredAndUnknownItemOffers_When_GetMyOffers_Then_AllAreHidden()
    {
        AddNoShow(_claimer.Id, _burger.Id);                                  // own uncollected order
        var claimed = AddNoShow(_owner.Id, _burger.Id);                       // already claimed
        _claims.Claims.Add(OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(claimed), AddStudent("third", "Dan").Id, OfferTestData.NoShowAt).Value);
        AddNoShow(_owner.Id, Guid.NewGuid());                                 // menu item deleted
        var expired = OfferTestData.NoShowOrder(_owner.Id, OfferTestData.NoShowAt.AddHours(-3), (_burger.Id, 1, 12m));
        _orders.Orders.Add(expired);

        var result = await OffersHandler().HandleAsync(new GetMyOffersQuery(ClaimerUser));

        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoNoShowOrders_When_GetMyOffers_Then_EmptyListAndDefaultOptionsWork()
    {
        _orders.Orders.Add(OfferTestData.PlacedOrder(_owner.Id, OfferTestData.PickupStart, (_burger.Id, 1, 12m)));

        var result = await OffersHandler(options: null).HandleAsync(new GetMyOffersQuery(ClaimerUser));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_TwoOffers_When_GetMyOffers_Then_SoonestExpiringFirst()
    {
        var later = OfferTestData.NoShowOrder(_owner.Id, OfferTestData.NoShowAt.AddMinutes(5), (_burger.Id, 1, 12m));
        var sooner = AddNoShow(_owner.Id, _burger.Id);
        _orders.Orders.Insert(0, later);

        var result = await OffersHandler().HandleAsync(new GetMyOffersQuery(ClaimerUser));

        result.Value.Select(o => o.OfferId).Should().Equal(sooner.Lines[0].Id, later.Lines[0].Id);
    }

    // ---- ClaimOffer

    [Fact]
    public async Task Given_OpenOffer_When_Claim_Then_ReservedClaimStoredAndSourceOrderStaysNoShow()
    {
        var order = AddNoShow(_owner.Id, _burger.Id);

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand(ClaimerUser, order.Lines[0].Id, false));

        result.IsSuccess.Should().BeTrue();
        result.Value.OfferId.Should().Be(order.Lines[0].Id);
        result.Value.MenuItemName.Should().Be("Burger");
        result.Value.OfferPrice.Should().Be(6m);
        result.Value.Status.Should().Be(OfferClaimStatus.Reserved);
        result.Value.ClaimedAt.Should().Be(_clock.GetUtcNow());
        _claims.Claims.Should().ContainSingle().Which.ClaimedByStudentId.Should().Be(_claimer.Id);
        order.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public async Task Given_NoOptionsRegistered_When_Claim_Then_DefaultDiscountIsUsed()
    {
        var order = AddNoShow(_owner.Id, _burger.Id);
        var handler = new ClaimOfferHandler(_accounts, _students, _orders, _claims, _menuItems, _clock, NullLogger<ClaimOfferHandler>.Instance);

        var result = await handler.HandleAsync(new ClaimOfferCommand(ClaimerUser, order.Lines[0].Id, false));

        result.Value.OfferPrice.Should().Be(6m);
    }

    [Fact]
    public async Task Given_DishWithImage_When_GetMyOffers_Then_ImageUrlIsReturned()
    {
        var pizza = MenuItem.Create(Guid.NewGuid(), new Price(20m, Currency.EUR), "Pizza", "https://example.com/pizza.jpg").Value;
        _menuItems.Items.Add(pizza);
        AddNoShow(_owner.Id, pizza.Id);

        var result = await OffersHandler().HandleAsync(new GetMyOffersQuery(ClaimerUser));

        result.Value.Single().ImgUrl.Should().Be("https://example.com/pizza.jpg");
    }

    [Fact]
    public async Task Given_AccountWithoutProfile_When_Claim_Then_StudentProfileNotFound()
    {
        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand("nobody", Guid.NewGuid(), false));

        result.Error!.Code.Should().Be("StudentProfileNotFound");
    }

    [Fact]
    public async Task Given_AccountLinkedToDeletedStudent_When_Claim_Then_StudentNotFound()
    {
        _accounts.Link("ghost", Guid.NewGuid());

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand("ghost", Guid.NewGuid(), false));

        result.Error!.Code.Should().Be("StudentNotFound");
    }

    [Fact]
    public async Task Given_StudentSuspendedForNoShows_When_Claim_Then_SameRestrictionAsOrdering()
    {
        for (var i = 0; i < NoShowPenaltyPolicy.NoShowThreshold; i++)
        {
            AddNoShow(_claimer.Id, _burger.Id);
        }

        var order = AddNoShow(_owner.Id, _burger.Id);

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand(ClaimerUser, order.Lines[0].Id, false));

        result.Error!.Code.Should().Be("StudentSuspendedDueToNoShows");
        _claims.Claims.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownOffer_When_Claim_Then_OfferNotFound()
    {
        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand(ClaimerUser, Guid.NewGuid(), false));

        result.Error!.Code.Should().Be("OfferNotFound");
    }

    [Fact]
    public async Task Given_OfferForDeletedMenuItem_When_Claim_Then_OfferNotFound()
    {
        var order = AddNoShow(_owner.Id, Guid.NewGuid());

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand(ClaimerUser, order.Lines[0].Id, false));

        result.Error!.Code.Should().Be("OfferNotFound");
    }

    [Fact]
    public async Task Given_AllergicStudent_When_ClaimWithoutAcknowledging_Then_AllergenConflict()
    {
        AddStudent("allergic", "Eva", [Allergen.Gluten]);
        var order = AddNoShow(_owner.Id, _burger.Id);

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand("allergic", order.Lines[0].Id, false));

        result.Error!.Code.Should().Be("AllergenConflict");
        _claims.Claims.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AllergicStudent_When_ClaimAcknowledging_Then_Succeeds()
    {
        AddStudent("allergic", "Eva", [Allergen.Gluten]);
        var order = AddNoShow(_owner.Id, _burger.Id);

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand("allergic", order.Lines[0].Id, true));

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Given_AllergicStudentAndSafeDish_When_Claim_Then_Succeeds()
    {
        AddStudent("allergic", "Eva", [Allergen.Fish]);
        var order = AddNoShow(_owner.Id, _burger.Id);

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand("allergic", order.Lines[0].Id, false));

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Given_OwnUncollectedOrder_When_Claim_Then_OfferOwnOrderNotAllowed()
    {
        var order = AddNoShow(_claimer.Id, _burger.Id);

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand(ClaimerUser, order.Lines[0].Id, false));

        result.Error!.Code.Should().Be("OfferOwnOrderNotAllowed");
    }

    [Fact]
    public async Task Given_ExpiredOffer_When_Claim_Then_OfferExpiredConflict()
    {
        var order = AddNoShow(_owner.Id, _burger.Id);
        _clock.Advance(TimeSpan.FromHours(1));

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand(ClaimerUser, order.Lines[0].Id, false));

        result.Error!.Code.Should().Be("OfferExpiredConflict");
    }

    [Fact]
    public async Task Given_OfferAlreadyClaimed_When_ClaimAgain_Then_OfferClaimConflict()
    {
        var order = AddNoShow(_owner.Id, _burger.Id);
        AddStudent("second", "Dan");
        (await ClaimHandler().HandleAsync(new ClaimOfferCommand(ClaimerUser, order.Lines[0].Id, false))).IsSuccess.Should().BeTrue();

        var result = await ClaimHandler().HandleAsync(new ClaimOfferCommand("second", order.Lines[0].Id, false));

        result.Error!.Code.Should().Be("OfferClaimConflict");
        _claims.Claims.Should().ContainSingle();
    }

    // ---- GetMyOfferClaims

    [Fact]
    public async Task Given_AccountWithoutProfile_When_GetMyOfferClaims_Then_StudentProfileNotFound()
    {
        var handler = new GetMyOfferClaimsHandler(_accounts, _claims, _menuItems, NullLogger<GetMyOfferClaimsHandler>.Instance);

        var result = await handler.HandleAsync(new GetMyOfferClaimsQuery("nobody"));

        result.Error!.Code.Should().Be("StudentProfileNotFound");
    }

    [Fact]
    public async Task Given_OwnAndOthersClaims_When_GetMyOfferClaims_Then_OnlyOwnNewestFirstWithNames()
    {
        var first = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_owner.Id, _burger.Id)), _claimer.Id, OfferTestData.NoShowAt).Value;
        var second = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_owner.Id, Guid.NewGuid())), _claimer.Id, OfferTestData.NoShowAt.AddMinutes(1)).Value;
        var others = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_claimer.Id, _burger.Id)), _owner.Id, OfferTestData.NoShowAt).Value;
        _claims.Claims.AddRange([first, second, others]);
        var handler = new GetMyOfferClaimsHandler(_accounts, _claims, _menuItems, NullLogger<GetMyOfferClaimsHandler>.Instance);

        var result = await handler.HandleAsync(new GetMyOfferClaimsQuery(ClaimerUser));

        result.Value.Select(c => c.ClaimId).Should().Equal(second.Id, first.Id);
        result.Value.Select(c => c.MenuItemName).Should().Equal(OfferClaimMapping.UnknownName, "Burger");
    }

    // ---- Kitchen

    [Fact]
    public async Task Given_ReservedPickedUpAndOldClaims_When_GetKitchenOfferClaims_Then_OnlyTodaysReservedOldestFirst()
    {
        var older = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_owner.Id, _burger.Id)), _claimer.Id, OfferTestData.NoShowAt).Value;
        var newer = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_owner.Id, Guid.NewGuid())), Guid.NewGuid(), OfferTestData.NoShowAt.AddMinutes(2)).Value;
        var pickedUp = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_owner.Id, _burger.Id)), _claimer.Id, OfferTestData.NoShowAt).Value;
        pickedUp.MarkPickedUp(OfferTestData.NoShowAt.AddMinutes(3));
        var yesterday = OfferTestData.NoShowOrder(_owner.Id, OfferTestData.NoShowAt.AddDays(-1), (_burger.Id, 1, 12m));
        var stale = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(yesterday), _claimer.Id, OfferTestData.NoShowAt.AddDays(-1)).Value;
        _claims.Claims.AddRange([newer, pickedUp, stale, older]);
        var handler = new GetKitchenOfferClaimsHandler(_claims, _menuItems, _students, _clock, NullLogger<GetKitchenOfferClaimsHandler>.Instance);

        var result = await handler.HandleAsync(new GetKitchenOfferClaimsQuery());

        result.Value.Select(c => c.ClaimId).Should().Equal(older.Id, newer.Id);
        result.Value[0].StudentName.Should().Be("Ion Pop");
        result.Value[0].MenuItemName.Should().Be("Burger");
        result.Value[0].OfferPrice.Should().Be(6m);
        result.Value[1].StudentName.Should().Be(OfferClaimMapping.UnknownName);
        result.Value[1].MenuItemName.Should().Be(OfferClaimMapping.UnknownName);
    }

    [Fact]
    public async Task Given_UnknownClaim_When_MarkPickedUp_Then_OfferClaimNotFound()
    {
        var handler = new MarkOfferClaimPickedUpHandler(_claims, _clock, NullLogger<MarkOfferClaimPickedUpHandler>.Instance);

        var result = await handler.HandleAsync(new MarkOfferClaimPickedUpCommand(Guid.NewGuid()));

        result.Error!.Code.Should().Be("OfferClaimNotFound");
    }

    [Fact]
    public async Task Given_ReservedClaim_When_MarkPickedUp_Then_PickedUpNow()
    {
        var claim = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_owner.Id, _burger.Id)), _claimer.Id, OfferTestData.NoShowAt).Value;
        _claims.Claims.Add(claim);
        var handler = new MarkOfferClaimPickedUpHandler(_claims, _clock, NullLogger<MarkOfferClaimPickedUpHandler>.Instance);

        var result = await handler.HandleAsync(new MarkOfferClaimPickedUpCommand(claim.Id));

        result.Value.Should().Be(new MarkOfferClaimPickedUpResponse(claim.Id, OfferClaimStatus.PickedUp, _clock.GetUtcNow()));
    }

    [Fact]
    public async Task Given_PickedUpClaim_When_MarkPickedUpAgain_Then_PickupConflict()
    {
        var claim = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_owner.Id, _burger.Id)), _claimer.Id, OfferTestData.NoShowAt).Value;
        claim.MarkPickedUp(OfferTestData.NoShowAt);
        _claims.Claims.Add(claim);
        var handler = new MarkOfferClaimPickedUpHandler(_claims, _clock, NullLogger<MarkOfferClaimPickedUpHandler>.Instance);

        var result = await handler.HandleAsync(new MarkOfferClaimPickedUpCommand(claim.Id));

        result.Error!.Code.Should().Be("OfferClaimPickupConflict");
    }

    [Fact]
    public async Task Given_StorageFails_When_MarkPickedUp_Then_ErrorIsPassedThrough()
    {
        var claim = OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(AddNoShow(_owner.Id, _burger.Id)), _claimer.Id, OfferTestData.NoShowAt).Value;
        _claims.Claims.Add(claim);
        _claims.UpdateResult = dotnet_campus_canteen.Domain.Common.Result.Failure(new dotnet_campus_canteen.Domain.Common.Error("OfferClaimConflict", "stale"));
        var handler = new MarkOfferClaimPickedUpHandler(_claims, _clock, NullLogger<MarkOfferClaimPickedUpHandler>.Instance);

        var result = await handler.HandleAsync(new MarkOfferClaimPickedUpCommand(claim.Id));

        result.Error!.Code.Should().Be("OfferClaimConflict");
    }

    // ---- Admin summary

    [Fact]
    public async Task Given_NoDate_When_GetFoodRescueSummary_Then_UsesTodayFromClock()
    {
        var order = AddNoShow(_owner.Id, _burger.Id, quantity: 3);
        _claims.Claims.Add(OfferClaim.Create(Guid.NewGuid(), OfferTestData.SingleOffer(order), _claimer.Id, OfferTestData.NoShowAt).Value);
        var handler = new GetFoodRescueSummaryHandler(_orders, _claims, _clock, NullLogger<GetFoodRescueSummaryHandler>.Instance);

        var result = await handler.HandleAsync(new GetFoodRescueSummaryQuery(null));

        result.Value.Should().Be(new GetFoodRescueSummaryResponse(DateOnly.FromDateTime(OfferTestData.PickupStart), 3, 3, 0, 0, 100));
    }

    [Fact]
    public async Task Given_OtherDate_When_GetFoodRescueSummary_Then_CountsThatDayOnly()
    {
        AddNoShow(_owner.Id, _burger.Id, quantity: 3);
        var handler = new GetFoodRescueSummaryHandler(_orders, _claims, _clock, NullLogger<GetFoodRescueSummaryHandler>.Instance);
        var otherDay = new DateOnly(2026, 1, 1);

        var result = await handler.HandleAsync(new GetFoodRescueSummaryQuery(otherDay));

        result.Value.Should().Be(new GetFoodRescueSummaryResponse(otherDay, 0, 0, 0, 0, 0));
    }

    // ---- Options

    [Theory]
    [InlineData(1, 5, 1, 5)]
    [InlineData(90, 240, 90, 240)]
    [InlineData(0, 4, 50, 60)]
    [InlineData(91, 241, 50, 60)]
    public void Given_ConfiguredValues_When_GetEffective_Then_OutOfRangeFallsBackToDefaults(int discount, int minutes, int expectedDiscount, int expectedMinutes)
    {
        var options = new LastMinuteOfferOptions { DiscountPercent = discount, OfferDurationMinutes = minutes };

        options.GetEffectiveDiscountPercent().Should().Be(expectedDiscount);
        options.GetEffectiveDuration().Should().Be(TimeSpan.FromMinutes(expectedMinutes));
    }
}
