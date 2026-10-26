using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;

public class UpdateMenuItemPriceEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/price", Handle);
  }

  private static async Task<Results<Ok<UpdateMenuItemPriceResponse>, NotFound, BadRequest<string>>> Handle(
      Guid id,
      UpdateMenuItemPriceRequest request,
      IMenuItemRepository repo,
      ILogger<UpdateMenuItemPriceEndpoint> logger
      )
  {
    logger.LogInformation("Updating Price for MenuItem with ID {Id}", id);
    var item = await repo.GetByIdAsync(id);
    if (item is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    var price = new Price(request.Price, request.Currency);
    var result = item.SetPrice(price);
    if (result.IsFailure)
    {
      logger.LogWarning("Failed to update Price for MenuItem with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(result.Error!.Message);
    }

    var updateRepoResult = await repo.UpdateAsync(item);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update Price for MenuItem with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully updated Price for MenuItem with ID {Id}", id);
    var response = new UpdateMenuItemPriceResponse(item.Id, item.Price.Value, item.Price.Currency);
    return TypedResults.Ok(response);
  }
}
