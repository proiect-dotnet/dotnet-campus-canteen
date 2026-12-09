using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Students.GetStudentById;

namespace dotnet_campus_canteen.Features.Me.GetMe;

public class GetMeHandler : IQueryHandler<GetMeQuery, GetMeResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IQueryHandler<GetStudentByIdQuery, GetStudentByIdResponse> _getStudent;
  private readonly ILogger<GetMeHandler> _logger;

  public GetMeHandler(
      IStudentAccountRepository accountRepo,
      IQueryHandler<GetStudentByIdQuery, GetStudentByIdResponse> getStudent,
      ILogger<GetMeHandler> logger)
  {
    _accountRepo = accountRepo;
    _getStudent = getStudent;
    _logger = logger;
  }

  public async Task<Result<GetMeResponse>> HandleAsync(GetMeQuery query)
  {
    _logger.LogInformation("Fetching current account with roles {Roles}", string.Join(",", query.Roles));
    MeStudentDto? student = null;
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsSuccess)
    {
      var studentResult = await _getStudent.HandleAsync(new GetStudentByIdQuery(studentId.Value));
      if (studentResult.IsSuccess)
      {
        var s = studentResult.Value;
        student = new MeStudentDto(s.Id, s.FirstName, s.LastName, s.PhoneNumber, s.Allergies ?? [], s.CustomAllergies ?? []);
      }
      else
      {
        _logger.LogWarning("Linked student profile could not be loaded: {Message}", studentResult.Error!.Message);
      }
    }

    return Result.Success(new GetMeResponse(query.UserId, query.Username, query.FirstName, query.LastName, query.Roles, student));
  }
}
