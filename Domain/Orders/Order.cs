using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders.Events;
using dotnet_campus_canteen.Domain.ReadyTimes;

namespace dotnet_campus_canteen.Domain.Orders;

public class Order : AggregateRoot
{
  public Guid Id { get; init; }

  public Guid StudentId { get; private set; }

  public PickupWindow PickupWindow { get; private set; } = null!;

  public OrderStatus Status { get; private set; }

  public PaymentMethod PaymentMethod { get; private set; }

  public DateTimeOffset? ConfirmedAt { get; private set; }

  public DateTimeOffset? EstimatedReadyFrom { get; private set; }

  public DateTimeOffset? EstimatedReadyTo { get; private set; }

  public DateTimeOffset? NoShowAt { get; private set; }

  /// <summary>
  /// The loyalty reward code redeemed on this order, or null when none was used. Set once at
  /// creation via <see cref="ApplyLoyaltyRedemption"/>. Together with <see cref="RedeemedPoints"/>
  /// it lets the cancel/noshow hooks refund or forfeit the exact points without re-deriving them.
  /// </summary>
  public string? RewardCode { get; private set; }

  /// <summary>The loyalty points spent on this order, or null when no reward was redeemed.</summary>
  public long? RedeemedPoints { get; private set; }

  /// <summary>The RON discount applied by the redeemed reward, or null when none was used.</summary>
  public decimal? DiscountAmount { get; private set; }

  /// <summary>
  /// Optimistic-concurrency token. SQLite has no native rowversion, so this integer is
  /// bumped by <c>CampusCanteenDbContext</c> on every persisted modification and compared
  /// in the UPDATE's WHERE clause. It is a real (not shadow) property so it round-trips
  /// through <c>AsNoTracking</c> loads and detached updates; the domain never sets it.
  /// </summary>
  public int Version { get; private set; }

  private readonly List<OrderLine> _lines = [];

  public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();

  // RON is the canonical default currency for the canteen. An order with lines always
  // reports the currency of its first line (all lines share one currency; Order.Create
  // rejects mismatches). The empty-lines branch is unreachable through Order.Create,
  // which requires at least one line, but is kept as a safe, currency-correct fallback.
  public Price Total => new(
    _lines.Sum(line => line.UnitPrice.Value * line.Quantity),
    _lines.Count > 0 ? _lines[0].UnitPrice.Currency : Currency.RON
  );

  private Order()
  {
  }

  private Order(Guid id, Guid studentId, PickupWindow pickupWindow, IEnumerable<OrderLine> lines, PaymentMethod paymentMethod)
  {
    Id = id;
    StudentId = studentId;
    PickupWindow = pickupWindow;
    _lines.AddRange(lines);
    PaymentMethod = paymentMethod;
    // A card order must clear the payment gate before the kitchen can see it; a cash order
    // is placed straight away.
    Status = paymentMethod == PaymentMethod.Card ? OrderStatus.AwaitingPayment : OrderStatus.Placed;
  }

  public static Result<Order> Create(Guid id, Guid studentId, PickupWindow pickupWindow, IEnumerable<OrderLine> lines, PaymentMethod paymentMethod = PaymentMethod.Cash)
  {
    if (studentId == Guid.Empty)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", $"Can't set Order.StudentId to an empty Guid | Provided StudentId: {studentId}"));
    }

    if (!Enum.IsDefined(paymentMethod))
    {
      return Result.Failure<Order>(new Error("InvalidOrder", $"Can't create Order with an unknown PaymentMethod | Provided PaymentMethod: {paymentMethod}"));
    }

    if (pickupWindow is null)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", "Can't set Order.PickupWindow to null"));
    }

    if (lines is null)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", "Can't create Order with null lines | Order must contain at least one line"));
    }

    var linesList = lines.ToList();
    if (linesList.Count == 0)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", "Can't create Order without lines | Order must contain at least one line"));
    }

    var duplicateGroup = linesList
      .GroupBy(line => line.MenuItemId)
      .FirstOrDefault(group => group.Count() > 1);

    if (duplicateGroup is not null)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", $"Can't create Order with duplicate MenuItemId | Duplicate MenuItemId: {duplicateGroup.Key}"));
    }

    Currency firstCurrency = linesList[0].UnitPrice.Currency;
    bool hasMismatchedCurrency = linesList.Any(line => line.UnitPrice.Currency != firstCurrency);
    if (hasMismatchedCurrency)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", $"Can't create Order with lines having different currencies | Expected Currency: {firstCurrency}"));
    }

    return Result.Success(new Order(id, studentId, pickupWindow, linesList, paymentMethod));
  }

  // A card order sits in AwaitingPayment until payment is confirmed; this transition moves it
  // into Placed so the kitchen pipeline (Confirm/MarkCooking) can pick it up. Distinct from the
  // kitchen's Confirm() (Placed -> Cooking).
  public Result ConfirmPayment()
  {
    if (Status != OrderStatus.AwaitingPayment)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't confirm payment for Order when status is {Status} | Transition is only allowed from {OrderStatus.AwaitingPayment}"));
    }

    Status = OrderStatus.Placed;
    Raise(new OrderStatusChanged(Id, StudentId, Status, EstimatedReadyFrom, EstimatedReadyTo, null));
    return Result.Success();
  }

  public Result MarkCooking()
  {
    if (Status != OrderStatus.Placed)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as Cooking when status is {Status} | Transition is only allowed from {OrderStatus.Placed}"));
    }

    Status = OrderStatus.Cooking;
    Raise(new OrderStatusChanged(Id, StudentId, Status, EstimatedReadyFrom, EstimatedReadyTo, null));
    return Result.Success();
  }
  
  public Result Confirm(DateTimeOffset confirmedAt, ReadyTimeEstimate estimate)
  {
    if (Status != OrderStatus.Placed)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't confirm Order when status is {Status} | Transition is only allowed from {OrderStatus.Placed}"));
    }

    if (estimate is null || estimate.FromMinutes < 0 || estimate.ToMinutes < estimate.FromMinutes)
    {
      return Result.Failure(new Error("InvalidReadyTimeEstimate", $"Can't confirm Order with an invalid ready time estimate | Provided Estimate: {estimate}"));
    }

    Status = OrderStatus.Cooking;
    ConfirmedAt = confirmedAt;
    EstimatedReadyFrom = confirmedAt.AddMinutes(estimate.FromMinutes);
    EstimatedReadyTo = confirmedAt.AddMinutes(estimate.ToMinutes);
    Raise(new OrderStatusChanged(Id, StudentId, Status, EstimatedReadyFrom, EstimatedReadyTo, confirmedAt));
    return Result.Success();
  }
  
  public bool IsDueForAlmostReady(DateTimeOffset now, TimeSpan threshold)
  {
    return Status == OrderStatus.Cooking
           && EstimatedReadyFrom.HasValue
           && now >= EstimatedReadyFrom.Value - threshold;
  }
  
  public Result MarkAlmostReady()
  {
    if (Status != OrderStatus.Cooking)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as AlmostReady when status is {Status} | Transition is only allowed from {OrderStatus.Cooking}"));
    }

    Status = OrderStatus.AlmostReady;
    Raise(new OrderStatusChanged(Id, StudentId, Status, EstimatedReadyFrom, EstimatedReadyTo, null));
    return Result.Success();
  }

  public Result MarkReady()
  {
    if (Status != OrderStatus.Cooking && Status != OrderStatus.AlmostReady)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as Ready when status is {Status} | Transition is only allowed from {OrderStatus.Cooking} or {OrderStatus.AlmostReady}"));
    }

    Status = OrderStatus.Ready;
    Raise(new OrderStatusChanged(Id, StudentId, Status, EstimatedReadyFrom, EstimatedReadyTo, null));
    return Result.Success();
  }
  
  // cancel is allowed before the kitchen confirms the order: an unpaid card order
  // (AwaitingPayment) or a Placed order can still be cancelled. After confirmation the food is
  // being cooked, so Cooking, AlmostReady and Ready orders can't be cancelled (and their
  // ingredients are not restocked).
  public Result Cancel()
  {
    if (Status != OrderStatus.Placed && Status != OrderStatus.AwaitingPayment)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't cancel Order when status is {Status} | Transition is only allowed from {OrderStatus.Placed} or {OrderStatus.AwaitingPayment}"));
    }

    Status = OrderStatus.Cancelled;
    Raise(new OrderStatusChanged(Id, StudentId, Status, EstimatedReadyFrom, EstimatedReadyTo, null));
    return Result.Success();
  }

  public Result MarkPickedUp()
  {
    if (Status != OrderStatus.Placed && Status != OrderStatus.Cooking && Status != OrderStatus.AlmostReady && Status != OrderStatus.Ready)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as PickedUp when status is {Status} | Transition is only allowed from {OrderStatus.Placed}, {OrderStatus.Cooking}, {OrderStatus.AlmostReady}, or {OrderStatus.Ready}"));
    }

    Status = OrderStatus.PickedUp;
    Raise(new OrderStatusChanged(Id, StudentId, Status, EstimatedReadyFrom, EstimatedReadyTo, null));
    return Result.Success();
  }

  public Result MarkNoShow(DateTimeOffset? noShowAt = null)
  {
    if (Status != OrderStatus.Placed && Status != OrderStatus.Cooking && Status != OrderStatus.AlmostReady && Status != OrderStatus.Ready)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as NoShow when status is {Status} | Transition is only allowed from {OrderStatus.Placed}, {OrderStatus.Cooking}, {OrderStatus.AlmostReady}, or {OrderStatus.Ready}"));
    }

    Status = OrderStatus.NoShow;
    NoShowAt = noShowAt;
    Raise(new OrderStatusChanged(Id, StudentId, Status, EstimatedReadyFrom, EstimatedReadyTo, null));
    return Result.Success();
  }

  public bool IsDueForNoShow(DateTimeOffset now)
  {
    return (Status == OrderStatus.Placed || Status == OrderStatus.Cooking || Status == OrderStatus.AlmostReady || Status == OrderStatus.Ready)
           && now.UtcDateTime >= PickupWindow.End;
  }

  public Result MarkAsNoShow(TimeProvider timeProvider)
  {
    if (timeProvider is null)
    {
      return Result.Failure(new Error("InvalidTimeProvider", "TimeProvider cannot be null"));
    }

    var now = timeProvider.GetUtcNow();
    if (now.UtcDateTime < PickupWindow.End)
    {
      return Result.Failure(new Error("PickupWindowNotExpired", $"Cannot mark Order as NoShow before its pickup window has expired | PickupWindow End: {PickupWindow.End:s}, Current Time: {now:s}"));
    }

    return MarkNoShow(now);
  }

  /// <summary>
  /// Records that a loyalty reward was redeemed on this order. The caller (CreateOrderHandler)
  /// has already validated affordability and debited the loyalty account in the same transaction;
  /// this only stamps the order so the cancel-refund and noshow-forfeit hooks know what was spent.
  /// The order's <see cref="Total"/> stays the full subtotal; the payment is charged on the
  /// supplied final total. Allowed only at creation (before any status change past Placed/AwaitingPayment).
  /// </summary>
  public Result ApplyLoyaltyRedemption(string rewardCode, long redeemedPoints, decimal discountAmount)
  {
    if (Status != OrderStatus.Placed && Status != OrderStatus.AwaitingPayment)
    {
      return Result.Failure(new Error("InvalidLoyaltyRedemption", $"Cannot redeem loyalty points on an order in status {Status}."));
    }

    if (string.IsNullOrWhiteSpace(rewardCode))
    {
      return Result.Failure(new Error("InvalidLoyaltyRedemption", "Reward code cannot be empty."));
    }

    if (redeemedPoints <= 0)
    {
      return Result.Failure(new Error("InvalidLoyaltyRedemption", $"Redeemed points must be positive. Provided: {redeemedPoints}."));
    }

    if (discountAmount <= 0m)
    {
      return Result.Failure(new Error("InvalidLoyaltyRedemption", $"Discount amount must be positive. Provided: {discountAmount}."));
    }

    RewardCode = rewardCode;
    RedeemedPoints = redeemedPoints;
    DiscountAmount = discountAmount;
    return Result.Success();
  }

  /// <summary>
  /// The net amount the student actually pays in the order's currency: the subtotal minus any
  /// loyalty discount, never below zero. Points are earned on this (not the full subtotal).
  /// </summary>
  public decimal FinalTotal
  {
    get
    {
      var final = Total.Value - (DiscountAmount ?? 0m);
      return final < 0m ? 0m : final;
    }
  }

  public DateTimeOffset GetNoShowTimestamp() =>
    NoShowAt ?? new DateTimeOffset(DateTime.SpecifyKind(PickupWindow.End, DateTimeKind.Utc));

  public Result RemoveIngredientFromLine(Guid lineOrMenuItemId, Ingredient ingredient, MenuItem menuItem)
  {
    if (Status != OrderStatus.Placed)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Cannot modify ingredients for Order when status is {Status} | Modifications are only allowed when status is {OrderStatus.Placed}"));
    }

    var line = _lines.FirstOrDefault(l => l.Id == lineOrMenuItemId || l.MenuItemId == lineOrMenuItemId);
    if (line is null)
    {
      return Result.Failure(new Error("OrderLineNotFound", $"Order line with ID {lineOrMenuItemId} was not found in Order {Id}"));
    }

    return line.RemoveIngredient(ingredient, menuItem.Ingredients);
  }
}
