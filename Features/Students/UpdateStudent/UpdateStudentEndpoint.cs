using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudent;

public class UpdateStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentResponse>, NotFound, BadRequest<string>>> Handle(
      Guid id,
      UpdateStudentRequest request,
      IStudentRepository repo,
      ILogger<UpdateStudentEndpoint> logger
      )
  {
    logger.LogInformation("Updating Student with ID {Id}", id);
    var student = await repo.GetByIdAsync(id);
    if (student is null)
    {
      logger.LogWarning("Student with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    var fnResult = student.SetFirstName(request.FirstName);
    if (fnResult.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(fnResult.Error!.Message);
    }

    var lnResult = student.SetLastName(request.LastName);
    if (lnResult.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(lnResult.Error!.Message);
    }

    var pnResult = student.SetPhoneNumber(request.PhoneNumber);
    if (pnResult.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(pnResult.Error!.Message);
    }

    var updateRepoResult = await repo.UpdateAsync(student);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully updated Student with ID {Id}", id);
    var response = new UpdateStudentResponse(student.Id, student.FirstName, student.LastName, student.PhoneNumber);
    return TypedResults.Ok(response);
  }
}
