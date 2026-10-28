using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public class GetMenuItemsHandler : IQueryHandler<GetMenuItemsQuery, IReadOnlyList<GetMenuItemsResponse>>
{
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<GetMenuItemsHandler> _logger;

  public GetMenuItemsHandler(IMenuItemRepository menuItemRepo, IStockRepository stockRepo, ILogger<GetMenuItemsHandler> logger)
  {
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetMenuItemsResponse>>> HandleAsync(GetMenuItemsQuery query)
  {
    _logger.LogInformation("Fetching all MenuItems");
    var items = await _menuItemRepo.GetAllAsync();
    if (query.OnlyAvailable == true)
    {
      var stocks = _stockRepo.GetAllStocks();
      items = items.Where(item => item.Ingredients.All(i => stocks.TryGetValue(i, out var q) && q >= 1)).ToList();
    }

    IReadOnlyList<GetMenuItemsResponse> response = items.Select(MapToResponse).ToList();
    return Result.Success(response);
  }

  private static GetMenuItemsResponse MapToResponse(MenuItem item)
  {
    return new GetMenuItemsResponse(item.Id, item.Price.Value, item.Price.Currency, item.Name, item.ImgUrl, item.Description, item.Ingredients);
  }
}
