namespace dotnet_campus_canteen.Domain.Orders;

public static class PickupWindowAvailabilityService
{
  public const int DefaultMaxOrdersPerWindow = 20;
  public const int WindowDurationMinutes = 15;
  public const int MaxSearchSteps = 96; // Up to 24 hours in 15-minute intervals

  public static bool IsWindowCrowded(
      PickupWindow requestedWindow,
      IEnumerable<Order> orders,
      int maxOrdersPerWindow = DefaultMaxOrdersPerWindow)
  {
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
