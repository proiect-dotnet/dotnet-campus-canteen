using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.CreateStudent;

public class CreateStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static Results<Created<CreateStudentResponse>, BadRequest<string>> Handle(
      CreateStudentRequest request,
      IStudentRepository repo,
      ILogger<CreateStudentEndpoint> logger
      )
  {
    try
    {
      logger.LogInformation("Creating new Student with Name: {FirstName} {LastName}", request.FirstName, request.LastName);
      var newId = Guid.NewGuid();
      var student = new Student(newId, request.FirstName, request.LastName, request.PhoneNumber);
      repo.Add(student);
      logger.LogInformation("Successfully created Student with ID {Id} and Name {FirstName} {LastName}", student.Id, student.FirstName, student.LastName);
      var response = new CreateStudentResponse(newId);
      return TypedResults.Created($"/api/v1/student/{newId}", response);
    }
    catch (Exception ex)
    {
      logger.LogWarning("Failed to create Student with Name {FirstName} {LastName} due to validation error", request.FirstName, request.LastName);
      return TypedResults.BadRequest(ex.Message);
    }
  }
}
