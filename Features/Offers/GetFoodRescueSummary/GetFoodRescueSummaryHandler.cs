using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Offers.GetFoodRescueSummary;

/// <summary>"Saved vs thrown away" portions for one pickup day. Separate from the daily report, which is unchanged.</summary>
public class GetFoodRescueSummaryHandler : IQueryHandler<GetFoodRescueSummaryQuery, GetFoodRescueSummaryResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IOfferClaimRepository _claimRepo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<GetFoodRescueSummaryHandler> _logger;

  public GetFoodRescueSummaryHandler(
      IOrderRepository orderRepo,
      IOfferClaimRepository claimRepo,
      TimeProvider timeProvider,
      ILogger<GetFoodRescueSummaryHandler> logger)
  {
    _orderRepo = orderRepo;
    _claimRepo = claimRepo;
    _timeProvider = timeProvider;
    _logger = logger;
  }

  public async Task<Result<GetFoodRescueSummaryResponse>> HandleAsync(GetFoodRescueSummaryQuery query)
  {
    var date = query.Date ?? DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
    _logger.LogInformation("Generating food rescue summary for date {Date}", date);

    var noShowOrders = await _orderRepo.GetByStatusesAsync([OrderStatus.NoShow]);
    var claims = await _claimRepo.GetBySourceOrderIdsAsync(noShowOrders.Select(o => o.Id).ToList());
    var summary = FoodRescueCalculator.Summarize(date, noShowOrders, claims);

    return Result.Success(new GetFoodRescueSummaryResponse(
      summary.Date,
      summary.NoShowPortions,
      summary.SavedPortions,
      summary.PickedUpPortions,
      summary.WastedPortions,
      summary.SavedPercent));
  }
}
