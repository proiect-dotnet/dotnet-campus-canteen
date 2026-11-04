using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.RemoveOrderFromStudent;

public class RemoveOrderFromStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}/orders/{orderId:guid}", Handle);
  }

  private static async Task<Results<NoContent, NotFound<string>, BadRequest<string>>> Handle(
      Guid id,
      Guid orderId,
      IStudentRepository repo,
      ILogger<RemoveOrderFromStudentEndpoint> logger
      )
  {
    logger.LogInformation("Removing Order {OrderId} from Student {StudentId}", orderId, id);

    var student = await repo.GetByIdAsync(id);
    if (student is null)
    {
      var message = $"Student with ID {id} not found";
      logger.LogWarning("Student with ID {Id} not found: {Message}", id, message);
      return TypedResults.NotFound(message);
    }

    var removed = student.RemoveOrder(orderId);
    if (!removed)
    {
      var message = $"Order {orderId} not found in Student {id}";
      logger.LogWarning("Order {OrderId} not found in Student {StudentId}: {Message}", orderId, id, message);
      return TypedResults.NotFound(message);
    }

    var updateRepoResult = await repo.UpdateAsync(student);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully removed Order {OrderId} from Student {StudentId}", orderId, id);
    return TypedResults.NoContent();
  }
}
