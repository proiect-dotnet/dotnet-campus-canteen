using dotnet_campus_canteen.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.DeleteOrder;

public class DeleteOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}", Handle);
  }

  private static async Task<Results<NoContent, NotFound>> Handle(
      Guid id,
      IOrderRepository repo,
      ILogger<DeleteOrderEndpoint> logger
      )
  {
    logger.LogInformation("Deleting Order with ID {Id}", id);
    var deleteResult = await repo.DeleteAsync(id);
    if (deleteResult.IsFailure)
    {
      logger.LogWarning("Order with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    logger.LogInformation("Successfully deleted Order with ID {Id}", id);
    return TypedResults.NoContent();
  }
}
