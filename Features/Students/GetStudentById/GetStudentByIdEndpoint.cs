using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.GetStudentById;

public class GetStudentByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetStudentByIdResponse>, NotFound<string>>> Handle(
      Guid id,
      IStudentRepository repo,
      ILogger<GetStudentByIdEndpoint> logger
      )
  {
    logger.LogInformation("Fetching Student with ID {Id}", id);
    var student = await repo.GetByIdAsync(id);
    if (student is null)
    {
      var message = $"Student with ID {id} was not found";
      logger.LogWarning("Student with ID {Id} not found: {Message}", id, message);
      return TypedResults.NotFound(message);
    }

    var response = new GetStudentByIdResponse(student.Id, student.FirstName, student.LastName, student.PhoneNumber, student.OrderHistory.ToList());
    return TypedResults.Ok(response);
  }
}
