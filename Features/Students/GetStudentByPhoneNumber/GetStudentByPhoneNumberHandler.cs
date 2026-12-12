using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.GetStudentByPhoneNumber;

public class GetStudentByPhoneNumberHandler : IQueryHandler<GetStudentByPhoneNumberQuery, GetStudentByPhoneNumberResponse>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<GetStudentByPhoneNumberHandler> _logger;

  public GetStudentByPhoneNumberHandler(IStudentRepository repo, ILogger<GetStudentByPhoneNumberHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetStudentByPhoneNumberResponse>> HandleAsync(GetStudentByPhoneNumberQuery query)
  {
    _logger.LogInformation("Fetching Student with PhoneNumber {PhoneNumber}", query.PhoneNumber);
    var student = await _repo.GetByPhoneNumberAsync(query.PhoneNumber);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with PhoneNumber {query.PhoneNumber} was not found");
      _logger.LogWarning("Student with PhoneNumber {PhoneNumber} not found: {Message}", query.PhoneNumber, error.Message);
      return Result.Failure<GetStudentByPhoneNumberResponse>(error);
    }

    return Result.Success(new GetStudentByPhoneNumberResponse(student.Id, student.FirstName, student.LastName, student.PhoneNumber, student.OrderHistory.ToList()));
  }
}
