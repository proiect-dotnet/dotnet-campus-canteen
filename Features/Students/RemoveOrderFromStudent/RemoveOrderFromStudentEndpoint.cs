using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.RemoveOrderFromStudent;

public class RemoveOrderFromStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}/orders/{orderId:guid}", Handle);
  }

  private static async Task<Results<NoContent, NotFound<string>>> Handle(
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
      logger.LogWarning("Student with ID {Id} not found", id);
      return TypedResults.NotFound($"Student with ID {id} not found");
    }

    var removed = student.RemoveOrder(orderId);
    if (!removed)
    {
      logger.LogWarning("Order {OrderId} not found in Student {StudentId}", orderId, id);
      return TypedResults.NotFound($"Order {orderId} not found in Student {id}");
    }

    var updateRepoResult = await repo.UpdateAsync(student);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.NotFound(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully removed Order {OrderId} from Student {StudentId}", orderId, id);
    return TypedResults.NoContent();
  }
}
