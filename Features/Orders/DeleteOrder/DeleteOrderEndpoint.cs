using dotnet_campus_canteen.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.DeleteOrder;

public class DeleteOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}", Handle);
  }

  private static async Task<Results<NoContent, NotFound<string>, BadRequest<string>>> Handle(
      Guid id,
      IOrderRepository repo,
      ILogger<DeleteOrderEndpoint> logger
      )
  {
    logger.LogInformation("Deleting Order with ID {Id}", id);
    var deleteResult = await repo.DeleteAsync(id);
    if (deleteResult.IsFailure)
    {
      if (deleteResult.Error!.Code.EndsWith("NotFound", StringComparison.Ordinal))
      {
        logger.LogWarning("Order with ID {Id} not found: {Message}", id, deleteResult.Error!.Message);
        return TypedResults.NotFound(deleteResult.Error!.Message);
      }

      logger.LogWarning("Failed to delete Order with ID {Id}: {Message}", id, deleteResult.Error!.Message);
      return TypedResults.BadRequest(deleteResult.Error!.Message);
    }

    logger.LogInformation("Successfully deleted Order with ID {Id}", id);
    return TypedResults.NoContent();
  }
}
