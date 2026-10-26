using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public class UpdateMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateMenuItemResponse>, NotFound, BadRequest<string>>> Handle(
      Guid id,
      UpdateMenuItemRequest request,
      IMenuItemRepository repo,
      ILogger<UpdateMenuItemEndpoint> logger
      )
  {
    logger.LogInformation("Updating MenuItem with ID {Id}", id);
    var item = await repo.GetByIdAsync(id);
    if (item is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    if (request.Currency.HasValue && !Enum.IsDefined(request.Currency.Value))
    {
      logger.LogWarning("Failed to update MenuItem with ID {Id} due to validation error: {Message}", id, "Invalid currency value.");
      return TypedResults.BadRequest("Invalid currency value.");
    }

    var currency = request.Currency ?? item.Price.Currency;
    var price = new Price(request.Price, currency);

    var updateResult = item.UpdateDetails(request.Name, price, request.Description, request.ImgUrl, request.Ingredients);
    if (updateResult.IsFailure)
    {
      logger.LogWarning("Failed to update MenuItem with ID {Id} due to validation error: {Message}", id, updateResult.Error!.Message);
      return TypedResults.BadRequest(updateResult.Error!.Message);
    }

    var updateRepoResult = await repo.UpdateAsync(item);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update MenuItem with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully updated MenuItem with ID {Id}", id);

    var response = new UpdateMenuItemResponse(
        item.Id,
        item.Price.Value,
        item.Price.Currency,
        item.Name,
        item.ImgUrl,
        item.Description,
        item.Ingredients);

    return TypedResults.Ok(response);
  }
}
