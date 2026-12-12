using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Infrastructure;
using FsCheck;
using FsCheck.Xunit;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Property: draining an aggregate's domain events in SaveChanges writes exactly one
/// OutboxMessage row per raised event and leaves the aggregate's DomainEvents empty; an
/// aggregate that raised no events produces no rows. Exercised through a real
/// <see cref="CampusCanteenDbContext"/> over an in-memory SQLite connection (one open
/// connection for the lifetime of the DB) so the behavior is tested against the actual
/// SaveChanges path, not a stand-in.
/// </summary>
public class OutboxDrainPropertyTests
{
  // A Placed order can take up to four valid transitions before reaching a terminal state;
  // each transition raises exactly one OrderStatusChanged event. Mapping the generated count
  // onto a prefix of this chain lets the property drive 0..MaxEvents raised events.
  private const int MaxEvents = 4;

  [Property(MaxTest = 60)]
  public bool Draining_writes_one_row_per_raised_event_and_clears_them(int rawCount)
  {
    var eventCount = ((rawCount % (MaxEvents + 1)) + (MaxEvents + 1)) % (MaxEvents + 1);

    using var connection = new SqliteConnection("Data Source=:memory:");
    connection.Open();

    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(connection)
      .Options;

    using var context = new CampusCanteenDbContext(options);
    context.Database.EnsureCreated();

    var order = NewPlacedOrder();
    RaiseEvents(order, eventCount);

    // The aggregate carries exactly the events we raised before the drain runs.
    if (order.DomainEvents.Count != eventCount)
    {
      return false;
    }

    context.Orders.Add(order);
    context.SaveChangesAsync().GetAwaiter().GetResult();

    var rowsForOrder = context.OutboxMessages.AsNoTracking().Count();

    // Exactly one row per raised event, and the events were cleared so a re-save enqueues nothing.
    return rowsForOrder == eventCount && order.DomainEvents.Count == 0;
  }

  private static Order NewPlacedOrder()
  {
    var start = DateTime.UtcNow.AddHours(2);
    var pickupWindow = PickupWindow.Create(start, start.AddMinutes(15)).Value;
    var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(10m, Currency.EUR)).Value;
    return Order.Create(Guid.NewGuid(), Guid.NewGuid(), pickupWindow, [line]).Value;
  }

  // Apply the first `count` valid transitions from Placed, each raising one event.
  private static void RaiseEvents(Order order, int count)
  {
    if (count >= 1)
    {
      order.Confirm(DateTimeOffset.UtcNow, new ReadyTimeEstimate(10, 20));
    }

    if (count >= 2)
    {
      order.MarkAlmostReady();
    }

    if (count >= 3)
    {
      order.MarkReady();
    }

    if (count >= 4)
    {
      order.MarkPickedUp();
    }
  }
}
