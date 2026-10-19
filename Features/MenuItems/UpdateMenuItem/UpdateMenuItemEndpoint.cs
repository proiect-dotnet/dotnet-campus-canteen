using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public class UpdateMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static Results<Ok<UpdateMenuItemResponse>, NotFound, BadRequest<string>> Handle(
      Guid id,
      UpdateMenuItemRequest request,
      IMenuItemRepository repo,
      ILogger<UpdateMenuItemEndpoint> logger
      )
  {
    logger.LogInformation("Updating MenuItem with ID {Id}", id);
    var item = repo.GetById(id);
    if (item is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    try
    {
      if (request.Currency.HasValue && !Enum.IsDefined(request.Currency.Value))
      {
        throw new ArgumentOutOfRangeException(nameof(request.Currency), "Invalid currency value.");
      }

      var currency = request.Currency ?? item.Price.Currency;
      var price = new Price(request.Price, currency);

      item.UpdateDetails(request.Name, price, request.Description, request.ImgUrl);

      repo.Update(item);
      logger.LogInformation("Successfully updated MenuItem with ID {Id}", id);

      var response = new UpdateMenuItemResponse(
          item.Id,
          item.Price.Value,
          item.Price.Currency,
          item.Name,
          item.ImgUrl,
          item.Description);

      return TypedResults.Ok(response);
    }
    catch (Exception ex)
    {
      logger.LogWarning("Failed to update MenuItem with ID {Id} due to validation error: {Message}", id, ex.Message);
      return TypedResults.BadRequest(ex.Message);
    }
  }
}
