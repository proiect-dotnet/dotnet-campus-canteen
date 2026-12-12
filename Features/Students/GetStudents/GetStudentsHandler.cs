using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.GetStudents;

public class GetStudentsHandler : IQueryHandler<GetStudentsQuery, IReadOnlyList<GetStudentsResponse>>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<GetStudentsHandler> _logger;

  public GetStudentsHandler(IStudentRepository repo, ILogger<GetStudentsHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetStudentsResponse>>> HandleAsync(GetStudentsQuery query)
  {
    _logger.LogInformation("Fetching all Students");
    var students = await _repo.GetAllAsync();
    IReadOnlyList<GetStudentsResponse> response = students
      .Select(s => new GetStudentsResponse(s.Id, s.FirstName, s.LastName, s.PhoneNumber, s.OrderHistory.ToList(), s.Allergies, s.CustomAllergies))
      .ToList();
    return Result.Success(response);
  }
}
