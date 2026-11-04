using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.GetStudentByPhoneNumber;

public class GetStudentByPhoneNumberEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/phonenumber/{phoneNumber}", Handle);
  }

  private static async Task<Results<Ok<GetStudentByPhoneNumberResponse>, NotFound<string>>> Handle(
      string phoneNumber,
      IStudentRepository repo,
      ILogger<GetStudentByPhoneNumberEndpoint> logger
      )
  {
    logger.LogInformation("Fetching Student with PhoneNumber {PhoneNumber}", phoneNumber);
    var student = await repo.GetByPhoneNumberAsync(phoneNumber);
    if (student is null)
    {
      var message = $"Student with PhoneNumber {phoneNumber} was not found";
      logger.LogWarning("Student with PhoneNumber {PhoneNumber} not found: {Message}", phoneNumber, message);
      return TypedResults.NotFound(message);
    }

    var response = new GetStudentByPhoneNumberResponse(
        student.Id,
        student.FirstName,
        student.LastName,
        student.PhoneNumber,
        student.OrderHistory.ToList()
    );

    return TypedResults.Ok(response);
  }
}
