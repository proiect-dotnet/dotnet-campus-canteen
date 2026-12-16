using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Features.Offers;
using dotnet_campus_canteen.Features.Offers.GetMyOffers;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;
using dotnet_campus_canteen.Infrastructure.Authentication;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Features.Offers;

/// <summary>GET /api/v2/me/offers, POST /api/v2/me/offers/{offerId}/claim, GET /api/v2/me/offer-claims.</summary>
public class LastMinuteOffersTests : OfferTestBase
{
    [Fact]
    public async Task Given_AnotherStudentsNoShow_When_GetMyOffers_Then_Returns200WithDiscountedOffer()
    {
        // Arrange
        var (menuItemId, _, _) = await ArrangeStudentsAndMenuAsync();
        var order = await CreateNoShowOrderAsync(menuItemId, quantity: 2);

        // Act
        var response = await StudentClientFor(ClaimerUser).GetAsync("/api/v2/me/offers");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var offers = await response.Content.ReadFromJsonAsync<List<GetMyOffersResponse>>();
        var offer = offers.Should().ContainSingle().Subject;
        offer.OfferId.Should().Be((await OrderInDatabaseAsync(order.Id)).Lines[0].Id);
        offer.MenuItemName.Should().Be("Burger");
        offer.Quantity.Should().Be(2);
        offer.OriginalPrice.Should().Be(24.00m);
        offer.OfferPrice.Should().Be(12.00m);
        offer.DiscountPercent.Should().Be(50);
        offer.ExpiresAt.Should().Be(Now.AddMinutes(60));
        (await ClaimsInDatabaseAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OwnNoShow_When_OwnerGetsOffers_Then_Returns200WithoutOwnOffer()
    {
        // Arrange
        var (menuItemId, _, _) = await ArrangeStudentsAndMenuAsync();
        await CreateNoShowOrderAsync(menuItemId);

        // Act
        var response = await StudentClientFor(OwnerUser).GetAsync("/api/v2/me/offers");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<List<GetMyOffersResponse>>()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AccountWithoutProfile_When_GetMyOffers_Then_Returns404()
    {
        // Act
        var response = await StudentClientFor("no-profile").GetAsync("/api/v2/me/offers");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("no student profile");
    }

    [Fact]
    public async Task Given_AccountWithoutProfile_When_GetMyOfferClaims_Then_Returns404()
    {
        // Act
        var response = await StudentClientFor("no-profile").GetAsync("/api/v2/me/offer-claims");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ClaimsInDatabaseAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OpenOffer_When_ClaimWithCash_Then_Returns201WithPlacedOrderPricedAtOfferPriceVisibleInMyOrdersWithCashDuePayment()
    {
        // Arrange
        var (menuItemId, _, claimerId) = await ArrangeStudentsAndMenuAsync();
        var order = await CreateNoShowOrderAsync(menuItemId);
        var offerId = (await OrderInDatabaseAsync(order.Id)).Lines[0].Id;
        var bunsBefore = await StockAsync(Ingredient.Bun);

        // Act: claim with cash (default).
        var response = await StudentClientFor(ClaimerUser).PostAsJsonAsync($"/api/v2/me/offers/{offerId}/claim", new { PaymentMethod = PaymentMethod.Cash });

        // Assert: a real Placed order, charged the discounted OfferPrice.
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<CreateOrderResponse>())!;
        created.Status.Should().Be(OrderStatus.Placed);
        created.PaymentMethod.Should().Be(PaymentMethod.Cash);
        created.Total.Value.Should().Be(6.00m);
        created.Lines.Should().ContainSingle().Which.UnitPrice.Should().Be(6.00m);

        var createdOrder = await OrderInDatabaseAsync(created.Id);
        createdOrder.StudentId.Should().Be(claimerId);
        createdOrder.Status.Should().Be(OrderStatus.Placed);
        createdOrder.Total.Value.Should().Be(6.00m);

        // A CashDue payment accompanies the order (money collected at pickup).
        var payment = await PaymentForOrderAsync(created.Id);
        payment.Should().NotBeNull();
        payment!.Status.Should().Be(PaymentStatus.CashDue);

        // Stock is NOT re-deducted (the portion was already cooked for the no-show order) and the
        // source order keeps its NoShow status.
        (await StockAsync(Ingredient.Bun)).Should().Be(bunsBefore);
        (await OrderInDatabaseAsync(order.Id)).Status.Should().Be(OrderStatus.NoShow);

        // The claim row survives as the dedup record, linked to the created order.
        var storedClaim = (await ClaimsInDatabaseAsync()).Should().ContainSingle().Subject;
        storedClaim.OrderId.Should().Be(created.Id);
        storedClaim.ClaimedByStudentId.Should().Be(claimerId);

        // The offer is now a real order: it shows up in "My Orders" and is gone from the offers list.
        var myOrders = await StudentClientFor(ClaimerUser).GetFromJsonAsync<List<GetOrdersResponse>>("/api/v2/me/orders");
        myOrders.Should().Contain(o => o.Id == created.Id);
        (await StudentClientFor(ClaimerUser).GetFromJsonAsync<List<GetMyOffersResponse>>("/api/v2/me/offers")).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OpenOffer_When_ClaimWithCard_Then_AwaitingPaymentOrderHiddenFromKitchenUntilPaymentConfirmed()
    {
        // Arrange
        var (menuItemId, _, _) = await ArrangeStudentsAndMenuAsync();
        var order = await CreateNoShowOrderAsync(menuItemId);
        var offerId = (await OrderInDatabaseAsync(order.Id)).Lines[0].Id;

        // Act: claim with card.
        var response = await StudentClientFor(ClaimerUser).PostAsJsonAsync($"/api/v2/me/offers/{offerId}/claim", new { PaymentMethod = PaymentMethod.Card });

        // Assert: AwaitingPayment, with a provider reference the payment screen needs.
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<CreateOrderResponse>())!;
        created.Status.Should().Be(OrderStatus.AwaitingPayment);
        created.PaymentMethod.Should().Be(PaymentMethod.Card);
        created.PaymentReference.Should().NotBeNullOrEmpty();

        var payment = await PaymentForOrderAsync(created.Id);
        payment!.Method.Should().Be(PaymentMethod.Card);
        payment.Status.Should().Be(PaymentStatus.Pending);

        // The unpaid card order is hidden from the kitchen board until payment is confirmed.
        var kitchenBefore = await KitchenClient.GetFromJsonAsync<List<GetOrdersResponse>>("/api/v2/kitchen/orders");
        kitchenBefore.Should().NotContain(o => o.Id == created.Id);

        // Confirm payment (Fake provider demo path) → order becomes Placed and the kitchen sees it.
        var confirm = await StudentClientFor(ClaimerUser).PostAsync($"/api/v1/payments/orders/{created.Id}/confirm", null);
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);
        (await OrderInDatabaseAsync(created.Id)).Status.Should().Be(OrderStatus.Placed);

        var kitchenAfter = await KitchenClient.GetFromJsonAsync<List<GetOrdersResponse>>("/api/v2/kitchen/orders");
        kitchenAfter.Should().Contain(o => o.Id == created.Id);
    }

    [Fact]
    public async Task Given_ClaimedOffer_When_SecondStudentClaims_Then_Returns409AndOnlyOneOrderExists()
    {
        // Arrange
        var (menuItemId, _, claimerId) = await ArrangeStudentsAndMenuAsync();
        await CreateProfileAsync(StudentClientFor(SecondClaimerUser), "0744200003");
        var order = await CreateNoShowOrderAsync(menuItemId);
        var offerId = (await OrderInDatabaseAsync(order.Id)).Lines[0].Id;
        var firstResponse = await StudentClientFor(ClaimerUser).PostAsJsonAsync($"/api/v2/me/offers/{offerId}/claim", new { PaymentMethod = PaymentMethod.Cash });
        firstResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var firstOrderId = (await firstResponse.Content.ReadFromJsonAsync<CreateOrderResponse>())!.Id;

        // Act
        var response = await StudentClientFor(SecondClaimerUser).PostAsJsonAsync($"/api/v2/me/offers/{offerId}/claim", new { PaymentMethod = PaymentMethod.Cash });

        // Assert: the second claim is rejected and no second order was created for this offer line.
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("already been claimed");
        (await ClaimsInDatabaseAsync()).Should().ContainSingle().Which.ClaimedByStudentId.Should().Be(claimerId);
        var secondStudentOrders = await StudentClientFor(SecondClaimerUser).GetFromJsonAsync<List<GetOrdersResponse>>("/api/v2/me/orders");
        secondStudentOrders.Should().BeEmpty();
        (await ClaimsInDatabaseAsync()).Should().ContainSingle().Which.OrderId.Should().Be(firstOrderId);
    }

    [Fact]
    public async Task Given_OwnUncollectedOrder_When_OwnerClaims_Then_Returns400AndNothingStored()
    {
        // Arrange
        var (menuItemId, _, _) = await ArrangeStudentsAndMenuAsync();
        var order = await CreateNoShowOrderAsync(menuItemId);
        var offerId = (await OrderInDatabaseAsync(order.Id)).Lines[0].Id;

        // Act
        var response = await StudentClientFor(OwnerUser).PostAsync($"/api/v2/me/offers/{offerId}/claim", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("your own uncollected order");
        (await ClaimsInDatabaseAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownOffer_When_Claim_Then_Returns404AndNothingStored()
    {
        // Arrange
        await ArrangeStudentsAndMenuAsync();

        // Act
        var response = await StudentClientFor(ClaimerUser).PostAsync($"/api/v2/me/offers/{Guid.NewGuid()}/claim", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("was not found");
        (await ClaimsInDatabaseAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExpiredOffer_When_Claim_Then_Returns409ExpiredAndOfferIsNotListed()
    {
        // Arrange: a NoShow from two hours ago; the 60-minute offer window is over.
        var (menuItemId, ownerId, _) = await ArrangeStudentsAndMenuAsync();
        var start = Today.ToDateTime(new TimeOnly(12, 0));
        var line = OrderLine.Create(Guid.NewGuid(), menuItemId, 1, new Price(12m, Currency.USD)).Value;
        var order = Order.Create(Guid.NewGuid(), ownerId, PickupWindow.Create(start, start.AddMinutes(15)).Value, [line]).Value;
        order.MarkNoShow(Now.AddHours(-2));
        using (var dbScope = CreateDbScope())
        {
            dbScope.Db.Orders.Add(order);
            await dbScope.Db.SaveChangesAsync();
        }

        // Act
        var response = await StudentClientFor(ClaimerUser).PostAsync($"/api/v2/me/offers/{line.Id}/claim", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("no longer available");
        (await ClaimsInDatabaseAsync()).Should().BeEmpty();
        (await StudentClientFor(ClaimerUser).GetFromJsonAsync<List<GetMyOffersResponse>>("/api/v2/me/offers")).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AllergicStudent_When_ClaimWithoutThenWithAcknowledgement_Then_Returns409Then201()
    {
        // Arrange: the burger contains a bun (gluten).
        var (menuItemId, _, _) = await ArrangeStudentsAndMenuAsync();
        var allergic = StudentClientFor("allergic-eva");
        (await allergic.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "0744200009", Allergies = new[] { dotnet_campus_canteen.Domain.Allergens.Allergen.Gluten } })).EnsureSuccessStatusCode();
        var order = await CreateNoShowOrderAsync(menuItemId);
        var offerId = (await OrderInDatabaseAsync(order.Id)).Lines[0].Id;

        // Act
        var refused = await allergic.PostAsJsonAsync($"/api/v2/me/offers/{offerId}/claim", new { AcknowledgeAllergens = false });
        var accepted = await allergic.PostAsJsonAsync($"/api/v2/me/offers/{offerId}/claim", new { AcknowledgeAllergens = true });

        // Assert
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("allergens");
        accepted.StatusCode.Should().Be(HttpStatusCode.Created);
        (await ClaimsInDatabaseAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Given_ExpiredOrdersProcessedTwice_When_GetMyOffers_Then_OfferIsNotDuplicated()
    {
        // Arrange: an order whose pickup window ended at 00:15 today.
        var (menuItemId, _, _) = await ArrangeStudentsAndMenuAsync();
        var start = Today.ToDateTime(new TimeOnly(0, 0));
        (await StudentClientFor(OwnerUser).PostAsJsonAsync("/api/v2/me/orders", new
        {
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        // Act
        var first = await KitchenClient.PostAsync("/api/v2/kitchen/orders/process-expired", null);
        var second = await KitchenClient.PostAsync("/api/v2/kitchen/orders/process-expired", null);
        var offers = await StudentClientFor(ClaimerUser).GetFromJsonAsync<List<GetMyOffersResponse>>("/api/v2/me/offers");

        // Assert
        (await first.Content.ReadFromJsonAsync<ProcessExpiredOrdersResponse>())!.MarkedOrderIds.Should().ContainSingle();
        (await second.Content.ReadFromJsonAsync<ProcessExpiredOrdersResponse>())!.MarkedOrderIds.Should().BeEmpty();
        offers.Should().ContainSingle();
        (await ClaimsInDatabaseAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoToken_When_CallingStudentOfferRoutes_Then_Returns401()
    {
        // Act
        var list = await Client.GetAsync("/api/v2/me/offers");
        var claim = await Client.PostAsync($"/api/v2/me/offers/{Guid.NewGuid()}/claim", null);
        var claims = await Client.GetAsync("/api/v2/me/offer-claims");

        // Assert
        list.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        claim.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        claims.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_KitchenStaff_When_CallingStudentOfferRoutes_Then_Returns403AndNothingStored()
    {
        // Act
        var list = await KitchenClient.GetAsync("/api/v2/me/offers");
        var claim = await ClientFor(KeycloakRealmRoles.KitchenStaff, "cook").PostAsync($"/api/v2/me/offers/{Guid.NewGuid()}/claim", null);

        // Assert
        list.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        claim.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ClaimsInDatabaseAsync()).Should().BeEmpty();
    }
}
