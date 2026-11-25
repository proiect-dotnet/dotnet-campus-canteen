using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;

public class GetStudentPenaltyStatusHandler : IQueryHandler<GetStudentPenaltyStatusQuery, GetStudentPenaltyStatusResponse>
{
  private readonly IStudentRepository _studentRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<GetStudentPenaltyStatusHandler> _logger;

  public GetStudentPenaltyStatusHandler(
    IStudentRepository studentRepo,
    IOrderRepository orderRepo,
    TimeProvider timeProvider,
    ILogger<GetStudentPenaltyStatusHandler> logger)
  {
    _studentRepo = studentRepo;
    _orderRepo = orderRepo;
    _timeProvider = timeProvider;
    _logger = logger;
  }

  public async Task<Result<GetStudentPenaltyStatusResponse>> HandleAsync(GetStudentPenaltyStatusQuery query)
  {
    _logger.LogInformation("Fetching penalty status for Student with ID {StudentId}", query.StudentId);

    var studentExists = await _studentRepo.ExistsAsync(query.StudentId);
    if (!studentExists)
    {
      var error = new Error("StudentNotFound", $"Student with ID {query.StudentId} was not found");
      _logger.LogWarning("Student with ID {StudentId} not found: {Message}", query.StudentId, error.Message);
      return Result.Failure<GetStudentPenaltyStatusResponse>(error);
    }

    var orders = await _orderRepo.GetByStudentIdAsync(query.StudentId);
    var status = NoShowPenaltyPolicy.Evaluate(orders, _timeProvider);

    return Result.Success(new GetStudentPenaltyStatusResponse(
      status.IsRestricted,
      status.NoShowCountLast30Days,
      status.RestrictedUntil));
  }
}
