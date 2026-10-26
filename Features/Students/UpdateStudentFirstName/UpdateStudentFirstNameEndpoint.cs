using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentFirstName;

public class UpdateStudentFirstNameEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/firstname", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentFirstNameResponse>, NotFound, BadRequest<string>>> Handle(
      Guid id,
      UpdateStudentFirstNameRequest request,
      IStudentRepository repo,
      ILogger<UpdateStudentFirstNameEndpoint> logger
      )
  {
    logger.LogInformation("Updating FirstName for Student with ID {Id}", id);
    var student = await repo.GetByIdAsync(id);
    if (student is null)
    {
      logger.LogWarning("Student with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    var result = student.SetFirstName(request.FirstName);
    if (result.IsFailure)
    {
      logger.LogWarning("Failed to update FirstName for Student with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(result.Error!.Message);
    }

    var updateRepoResult = await repo.UpdateAsync(student);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update FirstName for Student with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully updated FirstName for Student with ID {Id}", id);
    var response = new UpdateStudentFirstNameResponse(student.Id, student.FirstName);
    return TypedResults.Ok(response);
  }
}
