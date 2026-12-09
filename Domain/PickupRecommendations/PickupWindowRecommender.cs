using System.Globalization;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Domain.PickupRecommendations;

/// <summary>
/// Picks the quietest realistic pickup window from the capacities computed by
/// <see cref="PickupWindowAvailabilityService.GetDailyWindowCapacities"/> (reused, not changed).
/// A window is a candidate only if it is not full, has not started yet and starts no earlier than
/// the moment the order can be ready. Among candidates the one with the fewest booked orders wins;
/// ties go to the earliest window.
/// </summary>
public static class PickupWindowRecommender
{
  public static PickupRecommendation Recommend(
    IReadOnlyList<PickupWindowCapacity> capacities,
    DateTime now,
    DateTime earliestReadyAt)
  {
    ArgumentNullException.ThrowIfNull(capacities);

    var loads = capacities
      .Select(c => new PickupWindowLoad(
        c.WindowStart,
        c.WindowEnd,
        c.BookedCount,
        c.MaxCapacity,
        c.RemainingSpots,
        LoadPercent(c.BookedCount, c.MaxCapacity),
        c.IsFull,
        GetUnavailableReason(c, now, earliestReadyAt),
        false))
      .ToList();

    var best = loads
      .Where(l => l.IsAvailable)
      .OrderBy(l => l.BookedCount)
      .ThenBy(l => l.WindowStart)
      .FirstOrDefault();

    if (best is null)
    {
      var anyFuture = loads.Any(l => l.UnavailableReason != PickupWindowUnavailableReason.Past);
      var reason = anyFuture
        ? "Toate intervalele în care comanda poate fi gata sunt pline."
        : "Nu mai sunt intervale de ridicare în această zi.";
      return new PickupRecommendation(loads.AsReadOnly(), null, reason);
    }

    var recommended = best with { IsRecommended = true };
    var index = loads.IndexOf(best);
    loads[index] = recommended;

    var text = $"Cel mai liniștit: {recommended.WindowStart.ToString("HH:mm", CultureInfo.InvariantCulture)}, {DescribeScheduledOrders(recommended.BookedCount)}";
    return new PickupRecommendation(loads.AsReadOnly(), recommended, text);
  }

  /// <summary>Romanian count phrase: "nicio comandă programată", "o comandă programată", "3 comenzi programate", "20 de comenzi programate".</summary>
  public static string DescribeScheduledOrders(int count) => count switch
  {
    <= 0 => "nicio comandă programată",
    1 => "o comandă programată",
    _ when count % 100 is >= 1 and <= 19 => $"{count} comenzi programate",
    _ => $"{count} de comenzi programate"
  };

  private static PickupWindowUnavailableReason? GetUnavailableReason(PickupWindowCapacity capacity, DateTime now, DateTime earliestReadyAt)
  {
    if (capacity.WindowStart <= now)
    {
      return PickupWindowUnavailableReason.Past;
    }

    if (capacity.IsFull)
    {
      return PickupWindowUnavailableReason.Full;
    }

    if (capacity.WindowStart < earliestReadyAt)
    {
      return PickupWindowUnavailableReason.NotReadyInTime;
    }

    return null;
  }

  private static int LoadPercent(int booked, int capacity) =>
    capacity <= 0 ? 100 : Math.Min(100, (int)Math.Round(100.0 * booked / capacity, MidpointRounding.AwayFromZero));
}
