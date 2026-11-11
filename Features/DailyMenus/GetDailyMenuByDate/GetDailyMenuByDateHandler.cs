using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;

public class GetDailyMenuByDateHandler : IQueryHandler<GetDailyMenuByDateQuery, GetDailyMenuByDateResponse>
{
  private readonly IDailyMenuRepository _repo;
  private readonly ILogger<GetDailyMenuByDateHandler> _logger;

  public GetDailyMenuByDateHandler(IDailyMenuRepository repo, ILogger<GetDailyMenuByDateHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetDailyMenuByDateResponse>> HandleAsync(GetDailyMenuByDateQuery query)
  {
    _logger.LogInformation("Fetching DailyMenu for date {Date}", query.Date);
    var menu = await _repo.GetByDateAsync(query.Date);
    if (menu is null)
    {
      var error = new Error("DailyMenuNotFound", $"DailyMenu for date {query.Date} was not found");
      _logger.LogWarning("DailyMenu for date {Date} not found: {Message}", query.Date, error.Message);
      return Result.Failure<GetDailyMenuByDateResponse>(error);
    }

    var response = new GetDailyMenuByDateResponse(menu.Id, menu.MenuDate, menu.MenuItemIds);
    return Result.Success(response);
  }
}
