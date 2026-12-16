using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Features.Offers;
using dotnet_campus_canteen.Features.Offers.GetFoodRescueSummary;
using dotnet_campus_canteen.Features.Offers.GetKitchenOfferClaims;
using dotnet_campus_canteen.Features.Offers.MarkOfferClaimPickedUp;
using dotnet_campus_canteen.Infrastructure.Authentication;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Offers;

/// <summary>GET /api/v2/kitchen/offer-claims, POST /api/v2/kitchen/offer-claims/{id}/picked-up, GET /api/v2/admin/reports/food-saved.</summary>
public class KitchenAndAdminOfferTests : OfferTestBase
{
    private async Task<(Guid ClaimId, Guid OrderId)> ArrangeClaimAsync(int quantity = 1)
    {
        var (menuItemId, _, _) = await ArrangeStudentsAndMenuAsync();
        var order = await CreateNoShowOrderAsync(menuItemId, quantity);
        var offerId = (await OrderInDatabaseAsync(order.Id)).Lines[0].Id;
        var res = await StudentClientFor(ClaimerUser).PostAsync($"/api/v2/me/offers/{offerId}/claim", null);
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        // The claim is now a real order; the dedup claim row still exists and drives the kitchen panel.
        var claim = (await ClaimsInDatabaseAsync()).Single(c => c.SourceOrderId == order.Id);
        return (claim.Id, order.Id);
    }

    [Fact]
    public async Task Given_ReservedOffer_When_KitchenListsOfferClaims_Then_Returns200WithStudentAndDish()
    {
        // Arrange
        var (claimId, orderId) = await ArrangeClaimAsync();

        // Act
        var response = await KitchenClient.GetAsync("/api/v2/kitchen/offer-claims");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var claims = await response.Content.ReadFromJsonAsync<List<GetKitchenOfferClaimsResponse>>();
        var claim = claims.Should().ContainSingle().Subject;
        claim.ClaimId.Should().Be(claimId);
        claim.SourceOrderId.Should().Be(orderId);
        claim.MenuItemName.Should().Be("Burger");
        claim.StudentName.Should().Be($"Test {ClaimerUser}");
        claim.OfferPrice.Should().Be(6.00m);
        (await ClaimsInDatabaseAsync()).Single().Status.Should().Be(OfferClaimStatus.Reserved);
    }

    [Fact]
    public async Task Given_ReservedOffer_When_KitchenMarksPickedUp_Then_Returns200PersistsAndLeavesTheList()
    {
        // Arrange
        var (claimId, _) = await ArrangeClaimAsync();

        // Act
        var response = await KitchenClient.PostAsync($"/api/v2/kitchen/offer-claims/{claimId}/picked-up", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<MarkOfferClaimPickedUpResponse>();
        body!.Status.Should().Be(OfferClaimStatus.PickedUp);
        body.PickedUpAt.Should().Be(Now);
        var stored = (await ClaimsInDatabaseAsync()).Single();
        stored.Status.Should().Be(OfferClaimStatus.PickedUp);
        stored.Version.Should().Be(1);
        (await KitchenClient.GetFromJsonAsync<List<GetKitchenOfferClaimsResponse>>("/api/v2/kitchen/offer-claims")).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_PickedUpClaim_When_MarkedAgain_Then_Returns409AndStaysPickedUp()
    {
        // Arrange
        var (claimId, _) = await ArrangeClaimAsync();
        (await KitchenClient.PostAsync($"/api/v2/kitchen/offer-claims/{claimId}/picked-up", null)).EnsureSuccessStatusCode();

        // Act
        var response = await KitchenClient.PostAsync($"/api/v2/kitchen/offer-claims/{claimId}/picked-up", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("already picked up");
        (await ClaimsInDatabaseAsync()).Single().Version.Should().Be(1);
    }

    [Fact]
    public async Task Given_UnknownClaim_When_MarkPickedUp_Then_Returns404()
    {
        // Act
        var response = await KitchenClient.PostAsync($"/api/v2/kitchen/offer-claims/{Guid.NewGuid()}/picked-up", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("was not found");
        (await ClaimsInDatabaseAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_Student_When_CallingKitchenOfferRoutes_Then_Returns403AndClaimUnchanged()
    {
        // Arrange
        var (claimId, _) = await ArrangeClaimAsync();

        // Act
        var list = await StudentClientFor(ClaimerUser).GetAsync("/api/v2/kitchen/offer-claims");
        var pickup = await StudentClientFor(ClaimerUser).PostAsync($"/api/v2/kitchen/offer-claims/{claimId}/picked-up", null);

        // Assert
        list.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        pickup.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ClaimsInDatabaseAsync()).Single().Status.Should().Be(OfferClaimStatus.Reserved);
    }

    [Fact]
    public async Task Given_Admin_When_KitchenOfferClaims_Then_Returns200BecauseAdminIsKitchenStaff()
    {
        // Act
        var response = await AdminClient.GetAsync("/api/v2/kitchen/offer-claims");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<List<GetKitchenOfferClaimsResponse>>()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OneOfTwoNoShowsClaimed_When_AdminGetsFoodSaved_Then_Returns200WithSavedAndWastedPortions()
    {
        // Arrange: 3 portions claimed, then one more uncollected portion nobody took.
        var (_, _) = await ArrangeClaimAsync(quantity: 3);
        var otherItem = await CreateOrderableMenuItemAsync();
        await CreateNoShowOrderAsync(otherItem);

        // Act
        var response = await AdminClient.GetAsync($"/api/v2/admin/reports/food-saved?date={Today:yyyy-MM-dd}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = await response.Content.ReadFromJsonAsync<GetFoodRescueSummaryResponse>();
        summary.Should().Be(new GetFoodRescueSummaryResponse(Today, NoShowPortions: 4, SavedPortions: 3, PickedUpPortions: 0, WastedPortions: 1, SavedPercent: 75));
        (await ClaimsInDatabaseAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Given_NoDate_When_AdminGetsFoodSaved_Then_Returns200ForToday()
    {
        // Act
        var response = await AdminClient.GetAsync("/api/v2/admin/reports/food-saved");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<GetFoodRescueSummaryResponse>()).Should().Be(new GetFoodRescueSummaryResponse(Today, 0, 0, 0, 0, 0));
    }

    [Fact]
    public async Task Given_InvalidDate_When_AdminGetsFoodSaved_Then_Returns400()
    {
        // Act
        var response = await AdminClient.GetAsync("/api/v2/admin/reports/food-saved?date=not-a-date");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Given_NonAdmin_When_GetFoodSaved_Then_Returns401Or403()
    {
        // Act
        var anonymous = await Client.GetAsync("/api/v2/admin/reports/food-saved");
        var kitchen = await KitchenClient.GetAsync("/api/v2/admin/reports/food-saved");
        var student = await ClientFor(KeycloakRealmRoles.Student, "s1").GetAsync("/api/v2/admin/reports/food-saved");

        // Assert
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        kitchen.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        student.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
