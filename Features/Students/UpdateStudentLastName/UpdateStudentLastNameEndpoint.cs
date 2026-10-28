using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentLastName;

public class UpdateStudentLastNameEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/lastname", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentLastNameResponse>, NotFound<string>, BadRequest<string>>> Handle(
      Guid id,
      UpdateStudentLastNameRequest request,
      IStudentRepository repo,
      ILogger<UpdateStudentLastNameEndpoint> logger
      )
  {
    logger.LogInformation("Updating LastName for Student with ID {Id}", id);
    var student = await repo.GetByIdAsync(id);
    if (student is null)
    {
      var message = $"Student with ID {id} was not found";
      logger.LogWarning("Student with ID {Id} not found: {Message}", id, message);
      return TypedResults.NotFound(message);
    }

    var result = student.SetLastName(request.LastName);
    if (result.IsFailure)
    {
      logger.LogWarning("Failed to update LastName for Student with ID {Id} due to validation error: {Message}", id, result.Error!.Message);
      return TypedResults.BadRequest(result.Error!.Message);
    }

    var updateRepoResult = await repo.UpdateAsync(student);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update LastName for Student with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully updated LastName for Student with ID {Id}", id);
    var response = new UpdateStudentLastNameResponse(student.Id, student.LastName);
    return TypedResults.Ok(response);
  }
}
