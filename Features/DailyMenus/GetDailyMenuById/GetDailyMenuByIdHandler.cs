using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;

public class GetDailyMenuByIdHandler : IQueryHandler<GetDailyMenuByIdQuery, GetDailyMenuByIdResponse>
{
  private readonly IDailyMenuRepository _repo;
  private readonly ILogger<GetDailyMenuByIdHandler> _logger;

  public GetDailyMenuByIdHandler(IDailyMenuRepository repo, ILogger<GetDailyMenuByIdHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetDailyMenuByIdResponse>> HandleAsync(GetDailyMenuByIdQuery query)
  {
    _logger.LogInformation("Fetching DailyMenu with ID {Id}", query.Id);
    var menu = await _repo.GetByIdAsync(query.Id);
    if (menu is null)
    {
      var error = new Error("DailyMenuNotFound", $"DailyMenu with ID {query.Id} was not found");
      _logger.LogWarning("DailyMenu with ID {Id} not found: {Message}", query.Id, error.Message);
      return Result.Failure<GetDailyMenuByIdResponse>(error);
    }

    var response = new GetDailyMenuByIdResponse(menu.Id, menu.MenuDate, menu.MenuItemIds);
    return Result.Success(response);
  }
}
