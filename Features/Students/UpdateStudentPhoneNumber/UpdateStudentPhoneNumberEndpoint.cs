using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentPhoneNumber;

public class UpdateStudentPhoneNumberEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/phonenumber", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentPhoneNumberResponse>, NotFound, BadRequest<string>>> Handle(
      Guid id,
      UpdateStudentPhoneNumberRequest request,
      IStudentRepository repo,
      ILogger<UpdateStudentPhoneNumberEndpoint> logger
      )
  {
    logger.LogInformation("Updating PhoneNumber for Student with ID {Id}", id);
    var student = await repo.GetByIdAsync(id);
    if (student is null)
    {
      logger.LogWarning("Student with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    var result = student.SetPhoneNumber(request.PhoneNumber);
    if (result.IsFailure)
    {
      logger.LogWarning("Failed to update PhoneNumber for Student with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(result.Error!.Message);
    }

    var updateRepoResult = await repo.UpdateAsync(student);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update PhoneNumber for Student with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully updated PhoneNumber for Student with ID {Id}", id);
    var response = new UpdateStudentPhoneNumberResponse(student.Id, student.PhoneNumber);
    return TypedResults.Ok(response);
  }
}
