using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Loyalty;

namespace dotnet_campus_canteen.Features.Offers.MarkOfferClaimPickedUp;

public class MarkOfferClaimPickedUpHandler : ICommandHandler<MarkOfferClaimPickedUpCommand, MarkOfferClaimPickedUpResponse>
{
  private readonly IOfferClaimRepository _repo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<MarkOfferClaimPickedUpHandler> _logger;
  private readonly IUnitOfWork? _unitOfWork;
  private readonly LoyaltyService? _loyaltyService;

  public MarkOfferClaimPickedUpHandler(
      IOfferClaimRepository repo,
      TimeProvider timeProvider,
      ILogger<MarkOfferClaimPickedUpHandler> logger,
      IUnitOfWork? unitOfWork = null,
      LoyaltyService? loyaltyService = null)
  {
    _repo = repo;
    _timeProvider = timeProvider;
    _logger = logger;
    _unitOfWork = unitOfWork;
    _loyaltyService = loyaltyService;
  }

  public async Task<Result<MarkOfferClaimPickedUpResponse>> HandleAsync(MarkOfferClaimPickedUpCommand command)
  {
    _logger.LogInformation("Marking offer claim with ID {Id} as picked up", command.Id);
    var claim = await _repo.GetByIdAsync(command.Id);
    if (claim is null)
    {
      var error = new Error("OfferClaimNotFound", $"Offer claim with ID {command.Id} was not found");
      _logger.LogWarning("Offer claim with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<MarkOfferClaimPickedUpResponse>(error);
    }

    var transition = claim.MarkPickedUp(_timeProvider.GetUtcNow());
    if (transition.IsFailure)
    {
      _logger.LogWarning("Invalid status transition for offer claim {Id}: {Message}", command.Id, transition.Error!.Message);
      return Result.Failure<MarkOfferClaimPickedUpResponse>(transition.Error!);
    }

    // The claim update and the food-waste loyalty award commit together: wrapping them in the unit
    // of work makes the point credit atomic with the pickup, and the ledger unique index keeps a
    // duplicated pickup from awarding twice.
    async Task<Result<MarkOfferClaimPickedUpResponse>> PersistAsync()
    {
      // Stage the loyalty award (account + ledger entry) first, then let the claim's UpdateAsync
      // run SaveChanges so the claim transition and the staged loyalty entities are written in one
      // SaveChanges call, inside the ambient transaction. Awarding is idempotent via the ledger
      // unique index, so a duplicated pickup never credits twice.
      if (_loyaltyService is not null)
      {
        var award = await _loyaltyService.AwardForOfferAsync(claim);
        if (award.IsFailure)
        {
          _logger.LogWarning("Failed to award loyalty points for offer claim {Id}: {Message}", command.Id, award.Error!.Message);
          return Result.Failure<MarkOfferClaimPickedUpResponse>(award.Error!);
        }
      }

      var updateResult = await _repo.UpdateAsync(claim);
      if (updateResult.IsFailure)
      {
        _logger.LogWarning("Failed to update offer claim with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
        return Result.Failure<MarkOfferClaimPickedUpResponse>(updateResult.Error!);
      }

      return Result.Success(new MarkOfferClaimPickedUpResponse(claim.Id, claim.Status, claim.PickedUpAt));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);
    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Successfully marked offer claim with ID {Id} as picked up", command.Id);
    return persistenceResult;
  }
}
