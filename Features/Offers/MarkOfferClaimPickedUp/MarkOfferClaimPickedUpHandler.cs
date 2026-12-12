using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Offers.MarkOfferClaimPickedUp;

public class MarkOfferClaimPickedUpHandler : ICommandHandler<MarkOfferClaimPickedUpCommand, MarkOfferClaimPickedUpResponse>
{
  private readonly IOfferClaimRepository _repo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<MarkOfferClaimPickedUpHandler> _logger;

  public MarkOfferClaimPickedUpHandler(
      IOfferClaimRepository repo,
      TimeProvider timeProvider,
      ILogger<MarkOfferClaimPickedUpHandler> logger)
  {
    _repo = repo;
    _timeProvider = timeProvider;
    _logger = logger;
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

    var updateResult = await _repo.UpdateAsync(claim);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update offer claim with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<MarkOfferClaimPickedUpResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully marked offer claim with ID {Id} as picked up", command.Id);
    return Result.Success(new MarkOfferClaimPickedUpResponse(claim.Id, claim.Status, claim.PickedUpAt));
  }
}
