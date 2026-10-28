using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.CreateStudent;

public class CreateStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateStudentResponse>, BadRequest<string>>> Handle(
      CreateStudentRequest request,
      IStudentRepository repo,
      ILogger<CreateStudentEndpoint> logger
      )
  {
    logger.LogInformation("Creating new Student with Name: {FirstName} {LastName}", request.FirstName, request.LastName);
    var newId = Guid.NewGuid();
    var result = Student.Create(newId, request.FirstName, request.LastName, request.PhoneNumber);
    if (result.IsFailure)
    {
      logger.LogWarning("Failed to create Student with Name {FirstName} {LastName} due to validation error: {Message}", request.FirstName, request.LastName, result.Error!.Message);
      return TypedResults.BadRequest(result.Error!.Message);
    }

    var student = result.Value;
    var addResult = await repo.AddAsync(student);
    if (addResult.IsFailure)
    {
      logger.LogWarning("Failed to create Student with Name {FirstName} {LastName}: {Message}", request.FirstName, request.LastName, addResult.Error!.Message);
      return TypedResults.BadRequest(addResult.Error!.Message);
    }

    logger.LogInformation("Successfully created Student with ID {Id} and Name {FirstName} {LastName}", student.Id, student.FirstName, student.LastName);
    var response = new CreateStudentResponse(newId);
    return TypedResults.Created($"/api/v1/student/{newId}", response);
  }
}
