using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public class GetMenuItemByIdHandler : IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<GetMenuItemByIdHandler> _logger;

  public GetMenuItemByIdHandler(IMenuItemRepository repo, ILogger<GetMenuItemByIdHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetMenuItemByIdResponse>> HandleAsync(GetMenuItemByIdQuery query)
  {
    _logger.LogInformation("Fetching MenuItem with ID {Id}", query.Id);
    var item = await _repo.GetByIdAsync(query.Id);
    if (item is null)
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {query.Id} was not found");
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", query.Id, error.Message);
      return Result.Failure<GetMenuItemByIdResponse>(error);
    }

    var response = new GetMenuItemByIdResponse(item.Id, item.Price.Value, item.Price.Currency, item.Name, item.ImgUrl, item.Description, item.Ingredients, item.IngredientCounts, item.GetAllergens());
    return Result.Success(response);
  }
}
