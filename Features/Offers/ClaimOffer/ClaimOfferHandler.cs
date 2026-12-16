using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Me;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Offers.ClaimOffer;

/// <summary>
/// Reserves a last-minute offer for the signed-in student. Stock is neither deducted again nor
/// restocked; the source order keeps its NoShow status. A concurrent second claim is rejected by
/// the unique index on the source order line (409 OfferClaimConflict).
/// </summary>
public class ClaimOfferHandler : ICommandHandler<ClaimOfferCommand, OfferClaimResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly IOfferClaimRepository _claimRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly TimeProvider _timeProvider;
  private readonly LastMinuteOfferOptions _options;
  private readonly ILogger<ClaimOfferHandler> _logger;

  public ClaimOfferHandler(
      IStudentAccountRepository accountRepo,
      IStudentRepository studentRepo,
      IOrderRepository orderRepo,
      IOfferClaimRepository claimRepo,
      IMenuItemRepository menuItemRepo,
      TimeProvider timeProvider,
      ILogger<ClaimOfferHandler> logger,
      IOptionsSnapshot<LastMinuteOfferOptions>? options = null)
  {
    _accountRepo = accountRepo;
    _studentRepo = studentRepo;
    _orderRepo = orderRepo;
    _claimRepo = claimRepo;
    _menuItemRepo = menuItemRepo;
    _timeProvider = timeProvider;
    _logger = logger;
    _options = options?.Value ?? new LastMinuteOfferOptions();
  }

  public async Task<Result<OfferClaimResponse>> HandleAsync(ClaimOfferCommand command)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(command.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot claim an offer for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<OfferClaimResponse>(studentId.Error!);
    }

    _logger.LogInformation("Claiming offer {OfferId} for Student {StudentId}", command.OfferId, studentId.Value);

    var student = await _studentRepo.GetByIdAsync(studentId.Value);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {studentId.Value} was not found");
      _logger.LogWarning("Student with ID {StudentId} not found: {Message}", studentId.Value, error.Message);
      return Result.Failure<OfferClaimResponse>(error);
    }

    // Same restriction as placing an order: a student banned for repeated no-shows cannot reserve either.
    var studentOrders = await _orderRepo.GetByStudentIdAsync(student.Id);
    var eligibility = student.EnsureEligibleForOrder(studentOrders, _timeProvider);
    if (eligibility.IsFailure)
    {
      _logger.LogWarning("Student {StudentId} is restricted from claiming offers: {Message}", student.Id, eligibility.Error!.Message);
      return Result.Failure<OfferClaimResponse>(eligibility.Error!);
    }

    var offers = await LastMinuteOfferSource.GetAllOffersAsync(_orderRepo, _options, _timeProvider);
    var offer = offers.FirstOrDefault(o => o.OfferId == command.OfferId);
    var menuItem = offer is null ? null : await _menuItemRepo.GetByIdAsync(offer.MenuItemId);
    if (offer is null || menuItem is null)
    {
      var error = new Error("OfferNotFound", $"Offer with ID {command.OfferId} was not found");
      _logger.LogWarning("Offer with ID {OfferId} not found: {Message}", command.OfferId, error.Message);
      return Result.Failure<OfferClaimResponse>(error);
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
        return Result.Failure<OfferClaimResponse>(error);
      }
    }

    var claimResult = OfferClaim.Create(Guid.NewGuid(), offer, student.Id, _timeProvider.GetUtcNow());
    if (claimResult.IsFailure)
    {
      _logger.LogWarning("Offer {OfferId} cannot be claimed by Student {StudentId}: {Message}", offer.OfferId, student.Id, claimResult.Error!.Message);
      return Result.Failure<OfferClaimResponse>(claimResult.Error!);
    }

    var claim = claimResult.Value;
    var addResult = await _claimRepo.AddAsync(claim);
    if (addResult.IsFailure)
    {
      _logger.LogWarning("Failed to claim offer {OfferId}: {Message}", offer.OfferId, addResult.Error!.Message);
      return Result.Failure<OfferClaimResponse>(addResult.Error!);
    }

    _logger.LogInformation("Successfully claimed offer {OfferId} as claim {ClaimId}", offer.OfferId, claim.Id);
    return Result.Success(OfferClaimMapping.ToResponse(claim, menuItem.Name));
  }
}
