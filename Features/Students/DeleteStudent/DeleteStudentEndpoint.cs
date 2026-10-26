using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.DeleteStudent;

public class DeleteStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}", Handle);
  }

  private static async Task<Results<NoContent, NotFound>> Handle(
      Guid id,
      IStudentRepository repo,
      ILogger<DeleteStudentEndpoint> logger
      )
  {
    logger.LogInformation("Deleting Student with ID {Id}", id);
    var deleteResult = await repo.DeleteAsync(id);
    if (deleteResult.IsFailure)
    {
      logger.LogWarning("Student with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    logger.LogInformation("Successfully deleted Student with ID {Id}", id);
    return TypedResults.NoContent();
  }
}
