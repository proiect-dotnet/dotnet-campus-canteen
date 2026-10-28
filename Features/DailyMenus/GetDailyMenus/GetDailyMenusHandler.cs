using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;

public class GetDailyMenusHandler : IQueryHandler<GetDailyMenusQuery, IReadOnlyList<GetDailyMenusResponse>>
{
  private readonly IDailyMenuRepository _repo;
  private readonly ILogger<GetDailyMenusHandler> _logger;

  public GetDailyMenusHandler(IDailyMenuRepository repo, ILogger<GetDailyMenusHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetDailyMenusResponse>>> HandleAsync(GetDailyMenusQuery query)
  {
    _logger.LogInformation("Fetching all DailyMenus");
    var items = await _repo.GetAllAsync();
    IReadOnlyList<GetDailyMenusResponse> response = items.Select(MapToResponse).ToList();
    return Result.Success(response);
  }

  private static GetDailyMenusResponse MapToResponse(DailyMenu menu)
  {
    return new GetDailyMenusResponse(menu.Id, menu.MenuDate, menu.MenuItemIds);
  }
}
