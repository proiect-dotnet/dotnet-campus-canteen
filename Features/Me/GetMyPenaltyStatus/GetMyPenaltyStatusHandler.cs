using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;

namespace dotnet_campus_canteen.Features.Me.GetMyPenaltyStatus;

public class GetMyPenaltyStatusHandler : IQueryHandler<GetMyPenaltyStatusQuery, GetStudentPenaltyStatusResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IQueryHandler<GetStudentPenaltyStatusQuery, GetStudentPenaltyStatusResponse> _inner;
  private readonly ILogger<GetMyPenaltyStatusHandler> _logger;

  public GetMyPenaltyStatusHandler(
      IStudentAccountRepository accountRepo,
      IQueryHandler<GetStudentPenaltyStatusQuery, GetStudentPenaltyStatusResponse> inner,
      ILogger<GetMyPenaltyStatusHandler> logger)
  {
    _accountRepo = accountRepo;
    _inner = inner;
    _logger = logger;
  }

  public async Task<Result<GetStudentPenaltyStatusResponse>> HandleAsync(GetMyPenaltyStatusQuery query)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot read penalty status for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<GetStudentPenaltyStatusResponse>(studentId.Error!);
    }

    return await _inner.HandleAsync(new GetStudentPenaltyStatusQuery(studentId.Value));
  }
}
