using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudent;

public class UpdateStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentResponse>, NotFound<string>, BadRequest<string>>> Handle(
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
      var message = $"Student with ID {id} was not found";
      logger.LogWarning("Student with ID {Id} not found: {Message}", id, message);
      return TypedResults.NotFound(message);
    }

    var fnCheck = Student.ValidateFirstName(request.FirstName);
    if (fnCheck.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} due to validation error: {Message}", id, fnCheck.Error!.Message);
      return TypedResults.BadRequest(fnCheck.Error!.Message);
    }

    var lnCheck = Student.ValidateLastName(request.LastName);
    if (lnCheck.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} due to validation error: {Message}", id, lnCheck.Error!.Message);
      return TypedResults.BadRequest(lnCheck.Error!.Message);
    }

    var pnCheck = Student.ValidatePhoneNumber(request.PhoneNumber);
    if (pnCheck.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} due to validation error: {Message}", id, pnCheck.Error!.Message);
      return TypedResults.BadRequest(pnCheck.Error!.Message);
    }

    student.SetFirstName(request.FirstName);
    student.SetLastName(request.LastName);
    student.SetPhoneNumber(request.PhoneNumber);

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
