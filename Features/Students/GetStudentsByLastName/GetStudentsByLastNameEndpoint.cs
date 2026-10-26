using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.GetStudentsByLastName;

public class GetStudentsByLastNameEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/lastname/{lastName}", Handle);
  }

  private static async Task<Ok<List<GetStudentsByLastNameResponse>>> Handle(
      string lastName,
      IStudentRepository repo,
      ILogger<GetStudentsByLastNameEndpoint> logger
      )
  {
    logger.LogInformation("Fetching Students with LastName {LastName}", lastName);
    var students = await repo.GetByLastNameAsync(lastName);
    var response = students.Select(s => new GetStudentsByLastNameResponse(
        s.Id,
        s.FirstName,
        s.LastName,
        s.PhoneNumber,
        s.OrderHistory.ToList()
    )).ToList();

    return TypedResults.Ok(response);
  }
}
