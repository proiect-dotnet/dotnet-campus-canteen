using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.GetOrders;

namespace dotnet_campus_canteen.Features.Me.GetMyOrders;

public class GetMyOrdersHandler : IQueryHandler<GetMyOrdersQuery, IReadOnlyList<GetOrdersResponse>>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IQueryHandler<GetOrdersQuery, IReadOnlyList<GetOrdersResponse>> _getOrders;
  private readonly ILogger<GetMyOrdersHandler> _logger;

  public GetMyOrdersHandler(
      IStudentAccountRepository accountRepo,
      IQueryHandler<GetOrdersQuery, IReadOnlyList<GetOrdersResponse>> getOrders,
      ILogger<GetMyOrdersHandler> logger)
  {
    _accountRepo = accountRepo;
    _getOrders = getOrders;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetOrdersResponse>>> HandleAsync(GetMyOrdersQuery query)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot list orders for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<IReadOnlyList<GetOrdersResponse>>(studentId.Error!);
    }

    return await _getOrders.HandleAsync(new GetOrdersQuery(studentId.Value));
  }
}
