using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;

namespace dotnet_campus_canteen.Features.Me.GetMyOrderReadyTime;

public class GetMyOrderReadyTimeHandler : IQueryHandler<GetMyOrderReadyTimeQuery, GetOrderReadyTimeResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly IQueryHandler<GetOrderReadyTimeQuery, GetOrderReadyTimeResponse> _inner;
  private readonly ILogger<GetMyOrderReadyTimeHandler> _logger;

  public GetMyOrderReadyTimeHandler(
      IStudentAccountRepository accountRepo,
      IOrderRepository orderRepo,
      IQueryHandler<GetOrderReadyTimeQuery, GetOrderReadyTimeResponse> inner,
      ILogger<GetMyOrderReadyTimeHandler> logger)
  {
    _accountRepo = accountRepo;
    _orderRepo = orderRepo;
    _inner = inner;
    _logger = logger;
  }

  public async Task<Result<GetOrderReadyTimeResponse>> HandleAsync(GetMyOrderReadyTimeQuery query)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot estimate Order {Id} for the current account: {Message}", query.Id, studentId.Error!.Message);
      return Result.Failure<GetOrderReadyTimeResponse>(studentId.Error!);
    }

    var owned = await _orderRepo.EnsureOwnOrderAsync(studentId.Value, query.Id);
    if (owned.IsFailure)
    {
      _logger.LogWarning("Cannot estimate Order {Id} for the current account: {Message}", query.Id, owned.Error!.Message);
      return Result.Failure<GetOrderReadyTimeResponse>(owned.Error!);
    }

    return await _inner.HandleAsync(new GetOrderReadyTimeQuery(query.Id));
  }
}
