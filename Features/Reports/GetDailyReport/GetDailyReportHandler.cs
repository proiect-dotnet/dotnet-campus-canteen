using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Reports.GetDailyReport;

public class GetDailyReportHandler : IQueryHandler<GetDailyReportQuery, GetDailyReportResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly ICanteenClock _clock;
  private readonly ILogger<GetDailyReportHandler> _logger;

  public GetDailyReportHandler(
      IOrderRepository orderRepo,
      IMenuItemRepository menuItemRepo,
      ICanteenClock clock,
      ILogger<GetDailyReportHandler> logger)
  {
    _orderRepo = orderRepo;
    _menuItemRepo = menuItemRepo;
    _clock = clock;
    _logger = logger;
  }

  public async Task<Result<GetDailyReportResponse>> HandleAsync(GetDailyReportQuery query)
  {
    // "Today" is the canteen's local day, the same definition the rest of the app uses.
    var targetDate = query.Date ?? _clock.Today();
    _logger.LogInformation("Generating daily report for date {Date}", targetDate);

    var orders = await _orderRepo.GetAllAsync();

    var dayOrders = orders
        .Where(o => DateOnly.FromDateTime(o.PickupWindow.Start) == targetDate)
        .ToList();

    var allMenuItems = await _menuItemRepo.GetAllAsync();
    var menuItems = allMenuItems.ToDictionary(m => m.Id);

    int totalOrders = dayOrders.Count;
    int placedCount = dayOrders.Count(o => o.Status == OrderStatus.Placed);
    int cookingCount = dayOrders.Count(o => o.Status == OrderStatus.Cooking);
    int almostReadyCount = dayOrders.Count(o => o.Status == OrderStatus.AlmostReady);
    int readyCount = dayOrders.Count(o => o.Status == OrderStatus.Ready);
    int pickedUpCount = dayOrders.Count(o => o.Status == OrderStatus.PickedUp);
    int cancelledCount = dayOrders.Count(o => o.Status == OrderStatus.Cancelled);
    int noShowCount = dayOrders.Count(o => o.Status == OrderStatus.NoShow);

    // Realized revenue excludes Cancelled orders (never happened) AND AwaitingPayment orders
    // (unpaid card orders that have not cleared the payment gate — counting them would inflate
    // revenue with money not yet collected). Once ConfirmPayment moves a card order to Placed it
    // counts normally. All other statuses represent an order the student is committed to.
    var validOrders = dayOrders
        .Where(o => o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.AwaitingPayment)
        .ToList();
    decimal totalRevenue = validOrders.Sum(o => o.Total.Value);
    // RON is the canteen's canonical default currency; use it when there are no orders
    // to read a currency from. Orders present always report their own line currency.
    var currency = validOrders.Count > 0 ? validOrders[0].Total.Currency : Currency.RON;

    var itemsSoldMap = new Dictionary<Guid, (int Quantity, decimal Revenue)>();
    foreach (var order in validOrders)
    {
      foreach (var line in order.Lines)
      {
        int prevQty = 0;
        decimal prevRev = 0m;
        if (itemsSoldMap.TryGetValue(line.MenuItemId, out var existing))
        {
          prevQty = existing.Quantity;
          prevRev = existing.Revenue;
        }

        itemsSoldMap[line.MenuItemId] = (
            prevQty + line.Quantity,
            prevRev + (line.Quantity * line.UnitPrice.Value)
        );
      }
    }

    var itemsSold = itemsSoldMap.Select(kvp =>
    {
      var itemId = kvp.Key;
      var (qty, rev) = kvp.Value;
      var name = menuItems.TryGetValue(itemId, out var item) ? item.Name : "Unknown";
      return new MenuItemSalesDto(itemId, name, qty, rev);
    }).OrderByDescending(i => i.PortionsSold).ToList();

    var response = new GetDailyReportResponse(
        targetDate,
        totalOrders,
        totalRevenue,
        currency,
        placedCount,
        cookingCount,
        almostReadyCount,
        readyCount,
        pickedUpCount,
        cancelledCount,
        noShowCount,
        itemsSold);

    _logger.LogInformation("Generated daily report for {Date}: {TotalOrders} orders, {TotalRevenue} {Currency}",
        targetDate, totalOrders, totalRevenue, currency);

    return Result.Success(response);
  }
}
