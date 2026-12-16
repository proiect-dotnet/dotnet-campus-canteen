using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Loyalty;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public class CreateOrderHandler : ICommandHandler<CreateOrderCommand, CreateOrderResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly IPaymentRepository _paymentRepo;
  private readonly IPaymentProvider _paymentProvider;
  private readonly ILogger<CreateOrderHandler> _logger;
  private readonly int _maxOrdersPerWindow;
  private readonly TimeProvider _timeProvider;
  private readonly IUnitOfWork? _unitOfWork;
  private readonly ILoyaltyRepository? _loyaltyRepo;
  private readonly LoyaltyService? _loyaltyService;
  private readonly LoyaltyRewardsOptions _loyaltyRewards;
  private readonly TimeOnly _orderCutoff;

  public static readonly TimeOnly OrderCutoff = new(10, 0);

  public CreateOrderHandler(
      IOrderRepository orderRepo,
      IStudentRepository studentRepo,
      IMenuItemRepository menuItemRepo,
      IStockRepository stockRepo,
      IPaymentRepository paymentRepo,
      IPaymentProvider paymentProvider,
      ILogger<CreateOrderHandler> logger,
      TimeProvider timeProvider,
      IOptionsSnapshot<PickupWindowOptions>? options = null,
      IUnitOfWork? unitOfWork = null,
      IOptionsSnapshot<OrdersOptions>? ordersOptions = null,
      ILoyaltyRepository? loyaltyRepo = null,
      LoyaltyService? loyaltyService = null,
      IOptionsSnapshot<LoyaltyRewardsOptions>? loyaltyRewards = null)
  {
    _orderRepo = orderRepo;
    _studentRepo = studentRepo;
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _paymentRepo = paymentRepo;
    _paymentProvider = paymentProvider;
    _logger = logger;
    _timeProvider = timeProvider;
    _unitOfWork = unitOfWork;
    _loyaltyRepo = loyaltyRepo;
    _loyaltyService = loyaltyService;
    _loyaltyRewards = loyaltyRewards?.Value ?? new LoyaltyRewardsOptions();
    _maxOrdersPerWindow = options?.Value?.GetEffectiveMaxOrdersPerWindow()
        ?? PickupWindowAvailabilityService.DefaultMaxOrdersPerWindow;

    // Use the configured cutoff when present and valid; otherwise fall back to the static default
    // so the two sibling handlers that reference CreateOrderHandler.OrderCutoff stay consistent.
    var cutoffHour = ordersOptions?.Value?.OrderCutoffHour;
    var cutoffMinute = ordersOptions?.Value?.OrderCutoffMinute;
    _orderCutoff = cutoffHour is >= 0 and <= 23 && cutoffMinute is >= 0 and <= 59
        ? new TimeOnly(cutoffHour.Value, cutoffMinute.Value)
        : OrderCutoff;
  }

  public async Task<Result<CreateOrderResponse>> HandleAsync(CreateOrderCommand command)
  {
    _logger.LogInformation("Creating new Order for Student {StudentId}", command.StudentId);

    var student = await _studentRepo.GetByIdAsync(command.StudentId);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.StudentId} was not found");
      _logger.LogWarning("Student with ID {StudentId} not found: {Message}", command.StudentId, error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    var studentOrders = await _orderRepo.GetByStudentIdAsync(command.StudentId);
    var eligibilityResult = student.EnsureEligibleForOrder(studentOrders, _timeProvider);
    if (eligibilityResult.IsFailure)
    {
      _logger.LogWarning("Student {StudentId} is restricted from placing orders: {Message}", command.StudentId, eligibilityResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(eligibilityResult.Error!);
    }

    var start = command.PickupWindow?.Start ?? command.Start ?? default;
    var end = command.PickupWindow?.End ?? command.End ?? default;
    var pickupWindowResult = PickupWindow.Create(start, end);
    if (pickupWindowResult.IsFailure)
    {
      _logger.LogWarning("Invalid PickupWindow for Order: {Message}", pickupWindowResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(pickupWindowResult.Error!);
    }

    var pickupWindow = pickupWindowResult.Value;

    // Orders close at 10:00 on the same day
    var now = _timeProvider.GetLocalNow();
    var pickupDate = DateOnly.FromDateTime(pickupWindow.Start.Date);
    var currentDate = DateOnly.FromDateTime(now.Date);
    if (pickupDate == currentDate && TimeOnly.FromTimeSpan(now.TimeOfDay) >= _orderCutoff)
    {
      var error = new Error(
        "OrdersClosedForToday",
        $"Orders close at {_orderCutoff} each day. Current time: {now:HH:mm}");
      _logger.LogWarning("Cannot place order after {Cutoff}: {Message}", _orderCutoff, error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    var windowDate = pickupWindow.Start.Date;
    var existingOrders = await _orderRepo.GetActiveByPickupDateRangeAsync(windowDate, windowDate.AddDays(2));
    if (PickupWindowAvailabilityService.IsWindowCrowded(pickupWindow, existingOrders, _maxOrdersPerWindow))
    {
      var closestWindow = PickupWindowAvailabilityService.FindClosestAvailableWindow(
          pickupWindow, existingOrders, _maxOrdersPerWindow, _timeProvider.GetUtcNow().UtcDateTime);

      var error = closestWindow is not null
          ? new Error("PickupWindowCrowded", $"Pickup window is too crowded. Closest available pickup window is {closestWindow.Start:s} - {closestWindow.End:s} | Provided Start: {pickupWindow.Start:s}, End: {pickupWindow.End:s}")
          : new Error("PickupWindowCrowded", $"Pickup window is too crowded | Provided Start: {pickupWindow.Start:s}, End: {pickupWindow.End:s}");

      _logger.LogWarning("PickupWindow {PickupWindow} is too crowded for Order: {Message}", pickupWindow, error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    var requestedMenuItemIds = command.Lines?.Select(l => l.MenuItemId).Distinct().ToList() ?? [];
    var requestedMenuItems = requestedMenuItemIds.Count > 0
        ? await _menuItemRepo.GetByIdsAsync(requestedMenuItemIds)
        : [];
    var menuItemsMap = requestedMenuItems.ToDictionary(m => m.Id);

    var orderLines = new List<OrderLine>();
    if (command.Lines is not null)
    {
      foreach (var line in command.Lines)
      {
        if (!menuItemsMap.TryGetValue(line.MenuItemId, out var menuItem))
        {
          var notFoundError = new Error("MenuItemNotFound", $"MenuItem with ID {line.MenuItemId} was not found");
          _logger.LogWarning("MenuItem with ID {MenuItemId} not found: {Message}", line.MenuItemId, notFoundError.Message);
          return Result.Failure<CreateOrderResponse>(notFoundError);
        }

        if (line.RemovedIngredients is not null && line.RemovedIngredients.Count > 0)
        {
          var availableIngredients = menuItem.Ingredients.ToList();
          foreach (var removed in line.RemovedIngredients)
          {
            if (!availableIngredients.Remove(removed))
            {
              var error = new Error("InvalidRemovedIngredient", $"Cannot remove ingredient '{removed}' because it is not part of MenuItem '{menuItem.Name}'");
              _logger.LogWarning("Invalid removed ingredient for MenuItem {MenuItemId}: {Message}", line.MenuItemId, error.Message);
              return Result.Failure<CreateOrderResponse>(error);
            }
          }
        }

        var lineResult = OrderLine.Create(Guid.NewGuid(), line.MenuItemId, line.Quantity, menuItem.Price, line.RemovedIngredients);
        if (lineResult.IsFailure)
        {
          _logger.LogWarning("Invalid OrderLine: {Message}", lineResult.Error!.Message);
          return Result.Failure<CreateOrderResponse>(lineResult.Error!);
        }

        if ((student.Allergies.Count > 0 || student.CustomAllergies.Count > 0) && !command.AcknowledgeAllergens)
        {
          var conflicts = AllergenMatcher.FindConflicts(student, menuItem, line.RemovedIngredients);
          if (conflicts.Count > 0)
          {
            var conflictError = new Error(
              "AllergenConflict",
              $"MenuItem '{menuItem.Name}' contains allergens matching student's allergies: {string.Join(", ", conflicts)}");
            _logger.LogWarning("Allergen conflict for Student {StudentId} on MenuItem {MenuItemId}: {Message}",
              command.StudentId, line.MenuItemId, conflictError.Message);
            return Result.Failure<CreateOrderResponse>(conflictError);
          }
        }

        orderLines.Add(lineResult.Value);
      }
    }

    var newId = Guid.NewGuid();
    var orderResult = Order.Create(newId, command.StudentId, pickupWindow, orderLines, command.PaymentMethod);
    if (orderResult.IsFailure)
    {
      _logger.LogWarning("Failed to create Order: {Message}", orderResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(orderResult.Error!);
    }

    var order = orderResult.Value;

    // Calculate required stocks for remaining ingredients
    var requiredStocks = new Dictionary<Ingredient, int>();
    if (command.Lines is not null)
    {
      foreach (var line in command.Lines)
      {
        var menuItem = menuItemsMap[line.MenuItemId];
        var remainingIngredients = menuItem.Ingredients.ToList();
        if (line.RemovedIngredients is not null)
        {
          foreach (var removed in line.RemovedIngredients)
          {
            remainingIngredients.Remove(removed);
          }
        }

        foreach (var ing in remainingIngredients)
        {
          requiredStocks[ing] = requiredStocks.GetValueOrDefault(ing, 0) + line.Quantity;
        }
      }
    }

    async Task<Result<CreateOrderResponse>> PersistAsync()
    {
      var deductResult = await _stockRepo.DeductStocksAsync(requiredStocks);
      if (deductResult.IsFailure)
      {
        _logger.LogWarning("Insufficient stock for Order creation: {Message}", deductResult.Error!.Message);
        return Result.Failure<CreateOrderResponse>(deductResult.Error!);
      }

      var addResult = await _orderRepo.AddAsync(order);
      if (addResult.IsFailure)
      {
        _logger.LogWarning("Failed to create Order with ID {OrderId}: {Message}", order.Id, addResult.Error!.Message);
        return Result.Failure<CreateOrderResponse>(addResult.Error!);
      }

      // Loyalty redemption (optional). Runs inside this same unit of work so the point debit and
      // the order creation commit atomically: two concurrent orders cannot spend the same balance
      // (LoyaltyAccount.Version makes the loser retry/conflict). The discount is stamped on the
      // order so the payment below — and all future earning/refund logic — use the final total.
      decimal discountAmount = 0m;
      long pointsRedeemed = 0;
      if (!string.IsNullOrWhiteSpace(command.RewardCode))
      {
        if (_loyaltyService is null || _loyaltyRepo is null)
        {
          return Result.Failure<CreateOrderResponse>(new Error("LoyaltyUnavailable", "Loyalty redemption is not available."));
        }

        var reward = _loyaltyRewards.Find(command.RewardCode);
        var subtotal = order.Total.Value;

        var accountResult = await _loyaltyRepo.GetOrCreateAccountAsync(order.StudentId);
        if (accountResult.IsFailure)
        {
          return Result.Failure<CreateOrderResponse>(accountResult.Error!);
        }

        // Validate against the tracked account's current balance; the actual debit re-checks and
        // the Version token resolves the concurrent last-point race (loser retries then fails 409).
        var validation = LoyaltyRedeemPolicy.Validate(reward, accountResult.Value.PointsBalance, subtotal);
        if (validation.IsFailure)
        {
          return Result.Failure<CreateOrderResponse>(validation.Error!);
        }

        var redeemResult = await _loyaltyService.RedeemAsync(accountResult.Value, reward!, order.Id);
        if (redeemResult.IsFailure)
        {
          return Result.Failure<CreateOrderResponse>(redeemResult.Error!);
        }

        discountAmount = reward!.DiscountRon;
        pointsRedeemed = redeemResult.Value;

        var stamp = order.ApplyLoyaltyRedemption(reward.Code, pointsRedeemed, discountAmount);
        if (stamp.IsFailure)
        {
          return Result.Failure<CreateOrderResponse>(stamp.Error!);
        }
      }

      // Every order gets exactly one Payment row. A card order creates a Pending payment plus a
      // provider PaymentIntent in this same transaction, so a provider failure rolls back the
      // order and the stock deduction. A cash order records a CashDue payment and never touches
      // the provider (money is collected at pickup).
      var now = _timeProvider.GetUtcNow();
      // Charge the net total after any loyalty discount (FinalTotal = subtotal - discount, >= 0).
      var amountMinorUnits = MoneyMinorUnits.FromDecimal(order.FinalTotal, order.Total.Currency);
      string? paymentReference = null;
      string? paymentClientSecret = null;

      if (order.PaymentMethod == PaymentMethod.Card)
      {
        var paymentResult = Payment.CreateForCard(Guid.NewGuid(), order.Id, amountMinorUnits, order.Total.Currency, now);
        if (paymentResult.IsFailure)
        {
          _logger.LogWarning("Failed to create card Payment for Order {OrderId}: {Message}", order.Id, paymentResult.Error!.Message);
          return Result.Failure<CreateOrderResponse>(paymentResult.Error!);
        }

        var payment = paymentResult.Value;

        var intentResult = await _paymentProvider.CreatePaymentIntentAsync(order.Id, amountMinorUnits, order.Total.Currency);
        if (intentResult.IsFailure)
        {
          _logger.LogWarning("Payment provider {Provider} failed to create an intent for Order {OrderId}: {Message}", _paymentProvider.Name, order.Id, intentResult.Error!.Message);
          return Result.Failure<CreateOrderResponse>(intentResult.Error!);
        }

        payment.AttachProviderReference(intentResult.Value.ProviderReference, now);
        paymentReference = intentResult.Value.ProviderReference;
        paymentClientSecret = intentResult.Value.ClientSecret;

        var addPaymentResult = await _paymentRepo.AddAsync(payment);
        if (addPaymentResult.IsFailure)
        {
          _logger.LogWarning("Failed to persist card Payment for Order {OrderId}: {Message}", order.Id, addPaymentResult.Error!.Message);
          return Result.Failure<CreateOrderResponse>(addPaymentResult.Error!);
        }
      }
      else
      {
        var paymentResult = Payment.CreateForCash(Guid.NewGuid(), order.Id, amountMinorUnits, order.Total.Currency, now);
        if (paymentResult.IsFailure)
        {
          _logger.LogWarning("Failed to create cash Payment for Order {OrderId}: {Message}", order.Id, paymentResult.Error!.Message);
          return Result.Failure<CreateOrderResponse>(paymentResult.Error!);
        }

        var addPaymentResult = await _paymentRepo.AddAsync(paymentResult.Value);
        if (addPaymentResult.IsFailure)
        {
          _logger.LogWarning("Failed to persist cash Payment for Order {OrderId}: {Message}", order.Id, addPaymentResult.Error!.Message);
          return Result.Failure<CreateOrderResponse>(addPaymentResult.Error!);
        }
      }

      return Result.Success(MapToResponse(order, paymentReference, paymentClientSecret, discountAmount, pointsRedeemed));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);

    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Successfully created Order with ID {OrderId}", order.Id);
    return persistenceResult;
  }

  private static CreateOrderResponse MapToResponse(Order order, string? paymentReference, string? paymentClientSecret, decimal discountAmount, long pointsRedeemed)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency, l.RemovedIngredients)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new CreateOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto, order.PaymentMethod, paymentReference, paymentClientSecret, discountAmount, pointsRedeemed);
  }
}
