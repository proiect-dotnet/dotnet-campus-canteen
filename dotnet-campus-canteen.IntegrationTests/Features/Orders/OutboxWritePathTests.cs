using System.Net;
using System.Text.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Orders.Events;
using Microsoft.EntityFrameworkCore;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

/// <summary>
/// Pins the Wave 2 transactional outbox write path against a real SQLite database: a
/// successful status transition over an HTTP endpoint writes exactly one unprocessed
/// OutboxMessage row (Type "OrderStatusChanged", deserializable payload) for that order,
/// committed in the same transaction as the aggregate change. A transition that does not
/// persist (the domain transition is rejected) leaves no new outbox row — atomicity holds.
/// </summary>
public class OutboxWritePathTests : OrderLifecycleTestBase
{
  private static readonly JsonSerializerOptions PayloadOptions = new(JsonSerializerDefaults.Web);

  [Fact]
  public async Task Given_PlacedOrder_When_KitchenConfirms_Then_ExactlyOneUnprocessedOutboxRowIsWritten()
  {
    // Arrange
    var id = await CreatePlacedOrderAsync();

    // Act
    var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/confirm", null);

    // Assert: endpoint succeeded and the order is Cooking.
    response.StatusCode.Should().Be(HttpStatusCode.OK);
    var saved = await FindOrderAsync(id);
    saved!.Status.Should().Be(OrderStatus.Cooking);

    // Exactly one unprocessed outbox row for this order, with a deserializable payload.
    using var dbScope = CreateDbScope();
    var rows = await dbScope.Db.OutboxMessages.AsNoTracking().ToListAsync();
    var confirmRows = rows.Where(m => PayloadCarriesOrder(m.Payload, id)).ToList();

    confirmRows.Should().ContainSingle();
    var row = confirmRows[0];
    row.Type.Should().Be("OrderStatusChanged");
    row.ProcessedAt.Should().BeNull();
    row.Attempts.Should().Be(0);

    var evt = JsonSerializer.Deserialize<OrderStatusChanged>(row.Payload, PayloadOptions);
    evt.Should().NotBeNull();
    evt!.OrderId.Should().Be(id);
    evt.Status.Should().Be(OrderStatus.Cooking);
    evt.StudentId.Should().Be(saved.StudentId);
  }

  [Fact]
  public async Task Given_ConfirmedOrder_When_KitchenMarksReady_Then_ASecondUnprocessedOutboxRowIsWritten()
  {
    // Arrange
    var id = await CreateConfirmedOrderAsync();

    // Act
    var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/ready", null);

    // Assert
    response.StatusCode.Should().Be(HttpStatusCode.OK);
    (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Ready);

    using var dbScope = CreateDbScope();
    var rows = await dbScope.Db.OutboxMessages.AsNoTracking().ToListAsync();
    var forOrder = rows.Where(m => PayloadCarriesOrder(m.Payload, id)).ToList();

    // One row for Confirm (Cooking) and one for Ready — both unprocessed.
    forOrder.Should().HaveCount(2);
    forOrder.Should().OnlyContain(m => m.Type == "OrderStatusChanged" && m.ProcessedAt == null);

    var statuses = forOrder
      .Select(m => JsonSerializer.Deserialize<OrderStatusChanged>(m.Payload, PayloadOptions)!.Status)
      .ToList();
    statuses.Should().Contain(OrderStatus.Cooking);
    statuses.Should().Contain(OrderStatus.Ready);
  }

  [Fact]
  public async Task Given_AlreadyConfirmedOrder_When_KitchenConfirmsAgain_Then_NoAdditionalOutboxRowIsWritten()
  {
    // Arrange: confirming once writes exactly one row.
    var id = await CreateConfirmedOrderAsync();

    int RowsForOrder(DbScope scope) =>
      scope.Db.OutboxMessages.AsNoTracking().ToList().Count(m => PayloadCarriesOrder(m.Payload, id));

    using (var before = CreateDbScope())
    {
      RowsForOrder(before).Should().Be(1);
    }

    // Act: a second confirm is rejected by the domain transition and never persists.
    var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/confirm", null);

    // Assert: request failed, the order is unchanged, and no new outbox row exists.
    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Cooking);

    using var after = CreateDbScope();
    RowsForOrder(after).Should().Be(1);
  }

  [Fact]
  public async Task Given_UnknownOrder_When_KitchenConfirms_Then_NoOutboxRowIsWritten()
  {
    // Act: confirming a non-existent order fails before any transition or persist.
    var response = await Client.PostAsync($"/api/v1/kitchen/orders/{UnknownOrderId}/confirm", null);

    // Assert
    response.StatusCode.Should().Be(HttpStatusCode.NotFound);

    using var dbScope = CreateDbScope();
    var rows = await dbScope.Db.OutboxMessages.AsNoTracking().ToListAsync();
    rows.Where(m => PayloadCarriesOrder(m.Payload, UnknownOrderId)).Should().BeEmpty();
  }

  private static bool PayloadCarriesOrder(string payload, Guid orderId)
  {
    var evt = JsonSerializer.Deserialize<OrderStatusChanged>(payload, PayloadOptions);
    return evt is not null && evt.OrderId == orderId;
  }
}
