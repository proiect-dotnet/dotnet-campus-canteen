using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.GetStudents;

public class GetStudentsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Ok<List<GetStudentsResponse>>> Handle(
      IStudentRepository repo,
      ILogger<GetStudentsEndpoint> logger
      )
  {
    logger.LogInformation("Fetching all Students");
    var students = await repo.GetAllAsync();
    var response = students.Select(s => new GetStudentsResponse(s.Id, s.FirstName, s.LastName, s.PhoneNumber, s.OrderHistory.ToList())).ToList();
    return TypedResults.Ok(response);
  }
}
