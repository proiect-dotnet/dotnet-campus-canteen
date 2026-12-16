using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Me;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Offers.ClaimOffer;

/// <summary>
/// Claims a last-minute offer by turning it into a real <see cref="Order"/> for the signed-in
/// student, so the offer behaves like any normal order: it gets an order number / pickup code,
/// shows up in "My Orders", and flows through the same cash/card payment gate (card ⇒
/// AwaitingPayment + Payment(Pending) + PaymentIntent; cash ⇒ Placed + Payment(CashDue)).
/// <para>
/// Stock is deliberately NOT deducted. A last-minute offer is a portion already cooked for an
/// uncollected (NoShow) order; its ingredient stock was deducted when that original order was
/// placed. Deducting again would double-count the same food. The source order keeps its NoShow
/// status untouched.
/// </para>
/// <para>
/// The order line is priced at the discounted <c>OfferPrice</c> (not the current menu price) by
/// constructing the <see cref="OrderLine"/> with an explicit unit price, so the student is charged
/// the discount and <c>Order.Total</c> reflects it. Normal CreateOrder pricing is untouched.
/// </para>
/// <para>
/// The one-claim-per-offer guarantee is preserved: an <see cref="OfferClaim"/> row (unique on the
/// source order line) is still written, now inside the SAME unit of work as the order, so a
/// concurrent double-claim is rejected by the unique index (409 OfferClaimConflict) and the order
/// never commits on its own.
/// </para>
/// </summary>
public class ClaimOfferHandler : ICommandHandler<ClaimOfferCommand, CreateOrderResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly IOfferClaimRepository _claimRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IPaymentRepository _paymentRepo;
  private readonly IPaymentProvider _paymentProvider;
  private readonly TimeProvider _timeProvider;
  private readonly IUnitOfWork? _unitOfWork;
  private readonly LastMinuteOfferOptions _options;
  private readonly ILogger<ClaimOfferHandler> _logger;

  public ClaimOfferHandler(
      IStudentAccountRepository accountRepo,
      IStudentRepository studentRepo,
      IOrderRepository orderRepo,
      IOfferClaimRepository claimRepo,
      IMenuItemRepository menuItemRepo,
      IPaymentRepository paymentRepo,
      IPaymentProvider paymentProvider,
      TimeProvider timeProvider,
      ILogger<ClaimOfferHandler> logger,
      IUnitOfWork? unitOfWork = null,
      IOptionsSnapshot<LastMinuteOfferOptions>? options = null)
  {
    _accountRepo = accountRepo;
    _studentRepo = studentRepo;
    _orderRepo = orderRepo;
    _claimRepo = claimRepo;
    _menuItemRepo = menuItemRepo;
    _paymentRepo = paymentRepo;
    _paymentProvider = paymentProvider;
    _timeProvider = timeProvider;
    _unitOfWork = unitOfWork;
    _logger = logger;
    _options = options?.Value ?? new LastMinuteOfferOptions();
  }

  public async Task<Result<CreateOrderResponse>> HandleAsync(ClaimOfferCommand command)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(command.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot claim an offer for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<CreateOrderResponse>(studentId.Error!);
    }

    _logger.LogInformation("Claiming offer {OfferId} for Student {StudentId}", command.OfferId, studentId.Value);

    var student = await _studentRepo.GetByIdAsync(studentId.Value);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {studentId.Value} was not found");
      _logger.LogWarning("Student with ID {StudentId} not found: {Message}", studentId.Value, error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    // Same restriction as placing an order: a student banned for repeated no-shows cannot claim either.
    var studentOrders = await _orderRepo.GetByStudentIdAsync(student.Id);
    var eligibility = student.EnsureEligibleForOrder(studentOrders, _timeProvider);
    if (eligibility.IsFailure)
    {
      _logger.LogWarning("Student {StudentId} is restricted from claiming offers: {Message}", student.Id, eligibility.Error!.Message);
      return Result.Failure<CreateOrderResponse>(eligibility.Error!);
    }

    var offers = await LastMinuteOfferSource.GetAllOffersAsync(_orderRepo, _options, _timeProvider);
    var offer = offers.FirstOrDefault(o => o.OfferId == command.OfferId);
    var menuItem = offer is null ? null : await _menuItemRepo.GetByIdAsync(offer.MenuItemId);
    if (offer is null || menuItem is null)
    {
      var error = new Error("OfferNotFound", $"Offer with ID {command.OfferId} was not found");
      _logger.LogWarning("Offer with ID {OfferId} not found: {Message}", command.OfferId, error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    if ((student.Allergies.Count > 0 || student.CustomAllergies.Count > 0) && !command.AcknowledgeAllergens)
    {
      var conflicts = AllergenMatcher.FindConflicts(student, menuItem, offer.RemovedIngredients);
      if (conflicts.Count > 0)
      {
        var error = new Error(
          "AllergenConflict",
          $"MenuItem '{menuItem.Name}' contains allergens matching student's allergies: {string.Join(", ", conflicts)}");
        _logger.LogWarning("Allergen conflict for Student {StudentId} on offer {OfferId}: {Message}", student.Id, offer.OfferId, error.Message);
        return Result.Failure<CreateOrderResponse>(error);
      }
    }

    var now = _timeProvider.GetUtcNow();

    // The source order's pickup window is in the past (it was a no-show). The rescued portion is
    // ready now, so the offer order gets a fresh window starting now with the standard 15-minute
    // duration that PickupWindow.Create requires.
    var windowStart = now.UtcDateTime;
    var pickupWindowResult = PickupWindow.Create(windowStart, windowStart.AddMinutes(PickupWindowAvailabilityService.WindowDurationMinutes));
    if (pickupWindowResult.IsFailure)
    {
      _logger.LogWarning("Failed to build pickup window for offer order: {Message}", pickupWindowResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(pickupWindowResult.Error!);
    }

    // Price the line at the discounted OfferPrice. The offer's OfferPrice/OriginalPrice are line
    // totals (unit price × quantity), so the per-unit price is OfferPrice ÷ Quantity. Kept at full
    // decimal precision (NOT pre-rounded to 2 dp): rounding the per-unit price first and then
    // multiplying back by Quantity would drift the charged total from the advertised OfferPrice by
    // up to a few bani for quantities > 1. With the exact unit price, Order.Total = unitPrice ×
    // Quantity rounds back to exactly the OfferPrice the student was shown, and MoneyMinorUnits
    // rounds the final charge to the minor unit.
    var unitOfferPrice = new Price(offer.OfferPrice.Value / offer.Quantity, offer.OfferPrice.Currency);

    var lineResult = OrderLine.Create(Guid.NewGuid(), offer.MenuItemId, offer.Quantity, unitOfferPrice, offer.RemovedIngredients);
    if (lineResult.IsFailure)
    {
      _logger.LogWarning("Failed to build offer order line: {Message}", lineResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(lineResult.Error!);
    }

    var orderId = Guid.NewGuid();
    var orderResult = Order.Create(orderId, student.Id, pickupWindowResult.Value, [lineResult.Value], command.PaymentMethod);
    if (orderResult.IsFailure)
    {
      _logger.LogWarning("Failed to create offer order: {Message}", orderResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(orderResult.Error!);
    }

    var order = orderResult.Value;

    // The claim row is the atomic one-per-offer dedup record, linked to the created order.
    var claimResult = OfferClaim.Create(Guid.NewGuid(), offer, student.Id, orderId, now);
    if (claimResult.IsFailure)
    {
      _logger.LogWarning("Offer {OfferId} cannot be claimed by Student {StudentId}: {Message}", offer.OfferId, student.Id, claimResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(claimResult.Error!);
    }

    var claim = claimResult.Value;

    async Task<Result<CreateOrderResponse>> PersistAsync()
    {
      // Write the dedup record FIRST: if another request already claimed this offer line, the
      // unique index rejects it here (409) and the order/payment never commit. No stock is
      // deducted — the portion was already cooked for the original no-show order.
      var addClaimResult = await _claimRepo.AddAsync(claim);
      if (addClaimResult.IsFailure)
      {
        _logger.LogWarning("Failed to claim offer {OfferId}: {Message}", offer.OfferId, addClaimResult.Error!.Message);
        return Result.Failure<CreateOrderResponse>(addClaimResult.Error!);
      }

      var addOrderResult = await _orderRepo.AddAsync(order);
      if (addOrderResult.IsFailure)
      {
        _logger.LogWarning("Failed to create offer order {OrderId}: {Message}", order.Id, addOrderResult.Error!.Message);
        return Result.Failure<CreateOrderResponse>(addOrderResult.Error!);
      }

      var paymentResult = await OrderPaymentPersister.CreatePaymentForOrderAsync(order, _paymentRepo, _paymentProvider, now, _logger);
      if (paymentResult.IsFailure)
      {
        return Result.Failure<CreateOrderResponse>(paymentResult.Error!);
      }

      return Result.Success(MapToResponse(order, paymentResult.Value.PaymentReference, paymentResult.Value.PaymentClientSecret));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);

    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Successfully claimed offer {OfferId} as order {OrderId} (claim {ClaimId})", offer.OfferId, order.Id, claim.Id);
    return persistenceResult;
  }

  private static CreateOrderResponse MapToResponse(Order order, string? paymentReference, string? paymentClientSecret)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines
      .Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency, l.RemovedIngredients))
      .ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new CreateOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto, order.PaymentMethod, paymentReference, paymentClientSecret);
  }
}
