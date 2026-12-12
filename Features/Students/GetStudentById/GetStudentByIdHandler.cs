using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.GetStudentById;

public class GetStudentByIdHandler : IQueryHandler<GetStudentByIdQuery, GetStudentByIdResponse>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<GetStudentByIdHandler> _logger;

  public GetStudentByIdHandler(IStudentRepository repo, ILogger<GetStudentByIdHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetStudentByIdResponse>> HandleAsync(GetStudentByIdQuery query)
  {
    _logger.LogInformation("Fetching Student with ID {Id}", query.Id);
    var student = await _repo.GetByIdAsync(query.Id);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {query.Id} was not found");
      _logger.LogWarning("Student with ID {Id} not found: {Message}", query.Id, error.Message);
      return Result.Failure<GetStudentByIdResponse>(error);
    }

    return Result.Success(new GetStudentByIdResponse(student.Id, student.FirstName, student.LastName, student.PhoneNumber, student.OrderHistory.ToList(), student.Allergies, student.CustomAllergies));
  }
}
