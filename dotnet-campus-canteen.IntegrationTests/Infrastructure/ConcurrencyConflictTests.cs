using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Infrastructure;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Pins the Wave 3 typed-persistence boundary against a real SQLite database: a stale write
/// to an Order or StockItem (optimistic concurrency token out of date) now surfaces as a
/// Conflict error whose code <see cref="ErrorExtensions.GetKind"/> maps to
/// <see cref="ErrorKind.Conflict"/> (HTTP 409), instead of a generic DatabaseError (HTTP 500).
/// A not-found update still yields a NotFound error (HTTP 404).
///
/// Two DbContexts share one in-memory SQLite connection. The first reads and saves (bumping
/// the Version token); the second holds a now-stale copy and its save fails with
/// DbUpdateConcurrencyException, which the repository translates to a *Conflict error.
/// </summary>
public class ConcurrencyConflictTests : IDisposable
{
  private readonly SqliteConnection _connection;

  public ConcurrencyConflictTests()
  {
    _connection = new SqliteConnection("Data Source=:memory:");
    _connection.Open();

    using var context = NewContext();
    context.Database.EnsureCreated();
  }

  public void Dispose() => _connection.Dispose();

  private CampusCanteenDbContext NewContext()
  {
    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(_connection)
      .Options;
    return new CampusCanteenDbContext(options);
  }

  private static Order NewPlacedOrder()
  {
    var start = DateTime.UtcNow.AddHours(2);
    var pickupWindow = PickupWindow.Create(start, start.AddMinutes(15)).Value;
    var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(10m, Currency.EUR)).Value;
    return Order.Create(Guid.NewGuid(), Guid.NewGuid(), pickupWindow, [line]).Value;
  }

  [Fact]
  public async Task Given_StaleOrderUpdate_When_SaveRaces_Then_RepositoryReturnsConflictMappedTo409()
  {
    // Arrange: persist one order.
    var order = NewPlacedOrder();
    await using (var seed = NewContext())
    {
      (await new SqliteOrderRepository(seed).AddAsync(order)).IsSuccess.Should().BeTrue();
    }

    // Two contexts each load their own tracked copy (same Version).
    await using var contextA = NewContext();
    await using var contextB = NewContext();
    var loadedA = await contextA.Orders.FindAsync(order.Id);
    var loadedB = await contextB.Orders.FindAsync(order.Id);
    loadedA.Should().NotBeNull();
    loadedB.Should().NotBeNull();

    // Act: A commits first and bumps the Version token.
    loadedA!.Confirm(DateTimeOffset.UtcNow, new ReadyTimeEstimate(10, 20));
    (await new SqliteOrderRepository(contextA).UpdateAsync(loadedA)).IsSuccess.Should().BeTrue();

    // B now holds a stale copy; its update must conflict.
    loadedB!.Cancel();
    var result = await new SqliteOrderRepository(contextB).UpdateAsync(loadedB);

    // Assert: a Conflict error that maps to HTTP 409, not a 500 DatabaseError.
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("OrderConflict");
    result.Error.GetKind().Should().Be(ErrorKind.Conflict);
  }

  [Fact]
  public async Task Given_StaleStockUpdate_When_SaveRaces_Then_VersionTokenRaisesConcurrencyException()
  {
    // The stock repository's own write methods reload-before-write under a short lock, so a
    // DbUpdateConcurrencyException is not reachable through its public API in a single
    // process. This asserts the StockItem.Version token itself is wired: a raw stale save
    // (no reload) raises DbUpdateConcurrencyException, which the repository's
    // catch (DbUpdateConcurrencyException) would translate to a "StockConflict" (HTTP 409).
    await using var contextA = NewContext();
    await using var contextB = NewContext();
    var stockA = await contextA.Stocks.FindAsync(Ingredient.Potato);
    var stockB = await contextB.Stocks.FindAsync(Ingredient.Potato);
    stockA.Should().NotBeNull();
    stockB.Should().NotBeNull();

    // A commits first (SavingChanges bumps the Version token).
    stockA!.Quantity -= 1;
    await contextA.SaveChangesAsync();

    // B holds the stale copy; a direct save (no reload) must conflict on the Version token.
    stockB!.Quantity -= 1;
    var save = async () => await contextB.SaveChangesAsync();

    await save.Should().ThrowAsync<DbUpdateConcurrencyException>();
  }

  [Fact]
  public async Task Given_UpdateForUnknownOrder_When_Updated_Then_RepositoryReturnsNotFoundMappedTo404()
  {
    // Arrange: a detached order that was never persisted.
    var order = NewPlacedOrder();

    // Act
    await using var context = NewContext();
    var result = await new SqliteOrderRepository(context).UpdateAsync(order);

    // Assert: NotFound, which maps to HTTP 404.
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("OrderNotFound");
    result.Error.GetKind().Should().Be(ErrorKind.NotFound);
  }
}
