using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

public class CreateMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateMenuItemResponse>, BadRequest<string>>> Handle(
      CreateMenuItemRequest request,
      IMenuItemRepository repo,
      ILogger<CreateMenuItemEndpoint> logger
      )
  {
    logger.LogInformation("Creating new MenuItem with Name: {ItemName} and Price: {Price} {Currency}", request.Name, request.Price, request.Currency);
    var newId = Guid.NewGuid();
    var price = new Price(request.Price, request.Currency);
    var menuItemResult = MenuItem.Create(newId, price, request.Name, request.ImgUrl, request.Description, request.Ingredients);
    if (menuItemResult.IsFailure)
    {
      logger.LogWarning("Failed to create MenuItem with Name {name} due to validation error", request.Name);
      return TypedResults.BadRequest(menuItemResult.Error!.Message);
    }

    var menuItem = menuItemResult.Value;
    var addResult = await repo.AddAsync(menuItem);
    if (addResult.IsFailure)
    {
      logger.LogWarning("Failed to create MenuItem with Name {Name}: {Message}", request.Name, addResult.Error!.Message);
      return TypedResults.BadRequest(addResult.Error!.Message);
    }

    logger.LogInformation("Successfully created MenuItem with ID {Id} and Name {Name}", menuItem.Id, menuItem.Name);
    var response = new CreateMenuItemResponse(newId);
    return TypedResults.Created($"/api/v1/menuitem/{newId}", response);
  }
}
