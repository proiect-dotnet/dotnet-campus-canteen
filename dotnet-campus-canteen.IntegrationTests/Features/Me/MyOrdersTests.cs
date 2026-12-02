using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.CancelOrder;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrderById;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;
using dotnet_campus_canteen.Infrastructure.Authentication;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Me;

/// <summary>
/// The order slices under /api/v2/me: the student always comes from the token,
/// and another student's order behaves exactly like a missing one (404).
/// </summary>
public class MyOrdersTests : MeTestBase
{
    [Fact]
    public async Task Given_StudentWithProfile_When_CreateMyOrder_Then_Returns201ForTheTokenStudent()
    {
        // Arrange
        var client = StudentClientFor("ana");
        var studentId = await CreateProfileAsync(client, "0744000001");
        var itemId = await CreateOrderableMenuItemAsync();

        // Act
        var response = await client.PostAsJsonAsync("/api/v2/me/orders", TomorrowOrder(itemId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        body!.StudentId.Should().Be(studentId);
        body.Status.Should().Be(OrderStatus.Placed);

        using var dbScope = CreateDbScope();
        var saved = await dbScope.Db.Orders.FindAsync(body.Id);
        saved!.StudentId.Should().Be(studentId);
    }

    [Fact]
    public async Task Given_NoProfile_When_CreateMyOrder_Then_Returns404AndCreatesNoOrder()
    {
        // Arrange
        var client = StudentClientFor("no-profile");
        var itemId = await CreateOrderableMenuItemAsync();

        // Act
        var response = await client.PostAsJsonAsync("/api/v2/me/orders", TomorrowOrder(itemId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await response.Content.ReadAsStringAsync()).Should().Contain("no student profile");
        (await CountOrdersAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_TwoStudentsWithOrders_When_GetMyOrders_Then_ReturnsOnlyOwnOrders()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0744000002");
        var anaOrder = await PlaceMyOrderAsync(ana, itemId);
        var bob = StudentClientFor("bob");
        await CreateProfileAsync(bob, "0744000003");
        await PlaceMyOrderAsync(bob, itemId);

        // Act
        var response = await ana.GetAsync("/api/v2/me/orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetOrdersResponse>>();
        body!.Select(o => o.Id).Should().Equal(anaOrder);

        (await CountOrdersAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Given_OwnOrder_When_GetMyOrderById_Then_Returns200()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0744000004");
        var orderId = await PlaceMyOrderAsync(ana, itemId);

        // Act
        var response = await ana.GetAsync($"/api/v2/me/orders/{orderId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetOrderByIdResponse>();
        body!.Id.Should().Be(orderId);

        using var dbScope = CreateDbScope();
        (await dbScope.Db.Orders.FindAsync(orderId)).Should().NotBeNull();
    }

    [Fact]
    public async Task Given_AnotherStudentsOrder_When_GetMyOrderById_Then_Returns404()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0744000005");
        var anaOrder = await PlaceMyOrderAsync(ana, itemId);
        var bob = StudentClientFor("bob");
        await CreateProfileAsync(bob, "0744000006");

        // Act
        var response = await bob.GetAsync($"/api/v2/me/orders/{anaOrder}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        (await dbScope.Db.Orders.FindAsync(anaOrder)).Should().NotBeNull();
    }

    [Fact]
    public async Task Given_AnotherStudentsOrder_When_GetMyOrderReadyTime_Then_Returns404()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0744000007");
        var anaOrder = await PlaceMyOrderAsync(ana, itemId);
        var bob = StudentClientFor("bob");
        await CreateProfileAsync(bob, "0744000008");

        // Act
        var response = await bob.GetAsync($"/api/v2/me/orders/{anaOrder}/ready-time");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        (await dbScope.Db.Orders.FindAsync(anaOrder))!.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public async Task Given_OwnPlacedOrder_When_GetMyOrderReadyTime_Then_Returns200WithoutEstimateYet()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0744000009");
        var orderId = await PlaceMyOrderAsync(ana, itemId);

        // Act
        var response = await ana.GetAsync($"/api/v2/me/orders/{orderId}/ready-time");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetOrderReadyTimeResponse>();
        body!.Status.Should().Be(OrderStatus.Placed);
        body.EstimatedReadyFrom.Should().BeNull();

        using var dbScope = CreateDbScope();
        (await dbScope.Db.Orders.FindAsync(orderId))!.ConfirmedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_OwnPlacedOrder_When_CancelMyOrder_Then_Returns200AndPersistsCancelled()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0744000010");
        var orderId = await PlaceMyOrderAsync(ana, itemId);

        // Act
        var response = await ana.PostAsync($"/api/v2/me/orders/{orderId}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<CancelOrderResponse>();
        body!.Status.Should().Be(OrderStatus.Cancelled);

        using var dbScope = CreateDbScope();
        (await dbScope.Db.Orders.FindAsync(orderId))!.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task Given_AnotherStudentsOrder_When_CancelMyOrder_Then_Returns404AndOrderStaysPlaced()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0744000011");
        var anaOrder = await PlaceMyOrderAsync(ana, itemId);
        var bob = StudentClientFor("bob");
        await CreateProfileAsync(bob, "0744000012");

        // Act
        var response = await bob.PostAsync($"/api/v2/me/orders/{anaOrder}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        (await dbScope.Db.Orders.FindAsync(anaOrder))!.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public async Task Given_StudentWithProfile_When_GetMyPenaltyStatus_Then_Returns200NotRestricted()
    {
        // Arrange
        var ana = StudentClientFor("ana");
        await CreateProfileAsync(ana, "0744000013");

        // Act
        var response = await ana.GetAsync("/api/v2/me/penalty-status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetStudentPenaltyStatusResponse>();
        body!.IsRestricted.Should().BeFalse();
        body.NoShowCountLast30Days.Should().Be(0);

        (await CountOrdersAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_NoProfile_When_GetMyPenaltyStatus_Then_Returns404()
    {
        // Arrange
        var client = StudentClientFor("no-profile");

        // Act
        var response = await client.GetAsync("/api/v2/me/penalty-status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await FindAccountAsync("no-profile")).Should().BeNull();
    }

    [Fact]
    public async Task Given_StudentWith2RecentNoShows_When_GetMyPenaltyStatus_Then_Returns200NotRestrictedWithCount2()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff, "kitchen1");
        await CreateProfileAsync(ana, "0744000014");

        for (var i = 0; i < 2; i++)
        {
            var orderId = await PlaceMyOrderAsync(ana, itemId);
            var noShowRes = await kitchen.PostAsync($"/api/v2/kitchen/orders/{orderId}/no-show", null);
            noShowRes.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Act
        var response = await ana.GetAsync("/api/v2/me/penalty-status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetStudentPenaltyStatusResponse>();
        body.Should().Be(new GetStudentPenaltyStatusResponse(false, 2, null));
    }

    [Fact]
    public async Task Given_StudentWith3RecentNoShows_When_GetMyPenaltyStatusAndCreateMyOrder_Then_IsRestrictedAndReturns400WithExpiry()
    {
        // Arrange
        var itemId = await CreateOrderableMenuItemAsync();
        var ana = StudentClientFor("ana");
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff, "kitchen1");
        var studentId = await CreateProfileAsync(ana, "0744000015");

        for (var i = 0; i < 3; i++)
        {
            var orderId = await PlaceMyOrderAsync(ana, itemId);
            var noShowRes = await kitchen.PostAsync($"/api/v2/kitchen/orders/{orderId}/no-show", null);
            noShowRes.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Act 1: Check GET /api/v2/me/penalty-status
        var statusResponse = await ana.GetAsync("/api/v2/me/penalty-status");
        statusResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var penaltyStatus = await statusResponse.Content.ReadFromJsonAsync<GetStudentPenaltyStatusResponse>();
        penaltyStatus!.IsRestricted.Should().BeTrue();
        penaltyStatus.NoShowCountLast30Days.Should().Be(3);
        penaltyStatus.RestrictedUntil.Should().NotBeNull();

        // Act 2: Attempt to place a 4th order via POST /api/v2/me/orders
        var orderResponse = await ana.PostAsJsonAsync("/api/v2/me/orders", TomorrowOrder(itemId));

        // Assert
        orderResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errorBody = await orderResponse.Content.ReadAsStringAsync();
        errorBody.Should().Contain("temporarily suspended");
        errorBody.Should().Contain("3 no-show");
        errorBody.Should().Contain(penaltyStatus.RestrictedUntil!.Value.ToString("O"));

        using var dbScope = CreateDbScope();
        dbScope.Db.Orders.Count(o => o.StudentId == studentId).Should().Be(3);
        var bunStock = await dbScope.Db.Stocks.FindAsync(Ingredient.Bun);
        bunStock!.Quantity.Should().Be(97);
    }
}
