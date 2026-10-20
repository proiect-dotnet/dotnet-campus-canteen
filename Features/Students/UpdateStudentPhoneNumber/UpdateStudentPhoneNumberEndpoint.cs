using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentPhoneNumber;

public class UpdateStudentPhoneNumberEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/phonenumber", Handle);
  }

  private static Results<Ok<UpdateStudentPhoneNumberResponse>, NotFound, BadRequest<string>> Handle(
      Guid id,
      UpdateStudentPhoneNumberRequest request,
      IStudentRepository repo,
      ILogger<UpdateStudentPhoneNumberEndpoint> logger
      )
  {
    logger.LogInformation("Updating PhoneNumber for Student with ID {Id}", id);
    var student = repo.GetById(id);
    if (student is null)
    {
      logger.LogWarning("Student with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    try
    {
      student.SetPhoneNumber(request.PhoneNumber);
      repo.Update(student);
      logger.LogInformation("Successfully updated PhoneNumber for Student with ID {Id}", id);
      var response = new UpdateStudentPhoneNumberResponse(student.Id, student.PhoneNumber);
      return TypedResults.Ok(response);
    }
    catch (Exception ex)
    {
      logger.LogWarning("Failed to update PhoneNumber for Student with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(ex.Message);
    }
  }
}
