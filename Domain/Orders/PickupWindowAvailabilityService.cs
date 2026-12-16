namespace dotnet_campus_canteen.Domain.Orders;

public static class PickupWindowAvailabilityService
{
  public const int DefaultMaxOrdersPerWindow = 20;
  public const int WindowDurationMinutes = 15;
  public const int MaxSearchSteps = 96; // Up to 24 hours in 15-minute intervals
  public const int DefaultServiceStartMinutes = 11 * 60; // 11:00
  public const int DefaultServiceEndMinutes = 15 * 60; // 15:00

  public static IReadOnlyList<PickupWindowCapacity> GetDailyWindowCapacities(
      DateOnly date,
      IEnumerable<Order> orders,
      int maxOrdersPerWindow = DefaultMaxOrdersPerWindow,
      int serviceStartMinutes = DefaultServiceStartMinutes,
      int serviceEndMinutes = DefaultServiceEndMinutes)
  {
    ArgumentNullException.ThrowIfNull(orders);

    var dayStart = date.ToDateTime(TimeOnly.MinValue);
    var windowCounts = orders
        .Where(o => o.Status != OrderStatus.Cancelled && o.PickupWindow.Start.Date == dayStart)
        .GroupBy(o => o.PickupWindow)
        .ToDictionary(g => g.Key, g => g.Count());

    var slots = new List<PickupWindowCapacity>();
    for (int minute = serviceStartMinutes; minute + WindowDurationMinutes <= serviceEndMinutes; minute += WindowDurationMinutes)
    {
      var start = dayStart.AddMinutes(minute);
      var end = start.AddMinutes(WindowDurationMinutes);
      var window = PickupWindow.Create(start, end).Value;
      var bookedCount = windowCounts.GetValueOrDefault(window, 0);
      var remainingSpots = Math.Max(0, maxOrdersPerWindow - bookedCount);

      slots.Add(new PickupWindowCapacity(
          start,
          end,
          bookedCount,
          maxOrdersPerWindow,
          remainingSpots,
          bookedCount >= maxOrdersPerWindow));
    }

    return slots.AsReadOnly();
  }

  public static bool IsWindowCrowded(
      PickupWindow requestedWindow,
      IEnumerable<Order> orders,
      int maxOrdersPerWindow = DefaultMaxOrdersPerWindow)
  {
    // Every order that still holds the slot counts toward crowding: everything except Cancelled.
    // AwaitingPayment (unpaid card order) counts here on purpose so a student mid-payment reserves
    // the slot and a later order is redirected/blocked exactly as it would be by a Placed order.
    var count = orders.Count(o => o.Status != OrderStatus.Cancelled && o.PickupWindow == requestedWindow);
    return count >= maxOrdersPerWindow;
  }

  public static PickupWindow? FindClosestAvailableWindow(
      PickupWindow requestedWindow,
      IEnumerable<Order> orders,
      int maxOrdersPerWindow = DefaultMaxOrdersPerWindow,
      DateTime? referenceTime = null)
  {
    var activeOrders = orders
        .Where(o => o.Status != OrderStatus.Cancelled)
        .ToList();

    var windowCounts = activeOrders
        .GroupBy(o => o.PickupWindow)
        .ToDictionary(g => g.Key, g => g.Count());

    for (int step = 1; step <= MaxSearchSteps; step++)
    {
      // 1. Later window (+step * 15m) - preferred on ties
      var laterStart = requestedWindow.Start.AddMinutes(step * WindowDurationMinutes);
      var laterEnd = requestedWindow.End.AddMinutes(step * WindowDurationMinutes);
      var laterResult = PickupWindow.Create(laterStart, laterEnd);
      if (laterResult.IsSuccess)
      {
        var laterWindow = laterResult.Value;
        if (windowCounts.GetValueOrDefault(laterWindow, 0) < maxOrdersPerWindow)
        {
          return laterWindow;
        }
      }

      // 2. Earlier window (-step * 15m)
      var earlierStart = requestedWindow.Start.AddMinutes(-step * WindowDurationMinutes);
      var earlierEnd = requestedWindow.End.AddMinutes(-step * WindowDurationMinutes);

      bool isValidEarlier = true;
      if (referenceTime.HasValue && requestedWindow.Start >= referenceTime.Value && earlierStart < referenceTime.Value)
      {
        isValidEarlier = false;
      }
      else if (earlierStart < requestedWindow.Start.Date)
      {
        isValidEarlier = false;
      }

      if (isValidEarlier)
      {
        var earlierResult = PickupWindow.Create(earlierStart, earlierEnd);
        if (earlierResult.IsSuccess)
        {
          var earlierWindow = earlierResult.Value;
          if (windowCounts.GetValueOrDefault(earlierWindow, 0) < maxOrdersPerWindow)
          {
            return earlierWindow;
          }
        }
      }
    }

    return null;
  }
}
