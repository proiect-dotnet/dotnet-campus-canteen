using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.GetStudentsByLastName;

public class GetStudentsByLastNameHandler : IQueryHandler<GetStudentsByLastNameQuery, IReadOnlyList<GetStudentsByLastNameResponse>>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<GetStudentsByLastNameHandler> _logger;

  public GetStudentsByLastNameHandler(IStudentRepository repo, ILogger<GetStudentsByLastNameHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetStudentsByLastNameResponse>>> HandleAsync(GetStudentsByLastNameQuery query)
  {
    _logger.LogInformation("Fetching Students with LastName {LastName}", query.LastName);
    var students = await _repo.GetByLastNameAsync(query.LastName);
    IReadOnlyList<GetStudentsByLastNameResponse> response = students
      .Select(s => new GetStudentsByLastNameResponse(s.Id, s.FirstName, s.LastName, s.PhoneNumber, s.OrderHistory.ToList()))
      .ToList();
    return Result.Success(response);
  }
}
