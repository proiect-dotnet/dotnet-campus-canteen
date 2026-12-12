using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.GetOrders;

namespace dotnet_campus_canteen.Features.Me.GetMyOrders;

public class GetMyOrdersHandler : IQueryHandler<GetMyOrdersQuery, IReadOnlyList<GetOrdersResponse>>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IQueryHandler<GetOrdersQuery, IReadOnlyList<GetOrdersResponse>> _getOrders;
  private readonly ILogger<GetMyOrdersHandler> _logger;
  private readonly IOrderFeedbackRepository? _feedbackRepo;

  public GetMyOrdersHandler(
      IStudentAccountRepository accountRepo,
      IQueryHandler<GetOrdersQuery, IReadOnlyList<GetOrdersResponse>> getOrders,
      ILogger<GetMyOrdersHandler> logger,
      IOrderFeedbackRepository? feedbackRepo = null)
  {
    _accountRepo = accountRepo;
    _getOrders = getOrders;
    _logger = logger;
    _feedbackRepo = feedbackRepo;
  }

  public async Task<Result<IReadOnlyList<GetOrdersResponse>>> HandleAsync(GetMyOrdersQuery query)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot list orders for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<IReadOnlyList<GetOrdersResponse>>(studentId.Error!);
    }

    var ordersResult = await _getOrders.HandleAsync(new GetOrdersQuery(studentId.Value));
    if (ordersResult.IsFailure || _feedbackRepo is null || ordersResult.Value.Count == 0)
    {
      return ordersResult;
    }

    var orderIds = ordersResult.Value.Select(o => o.Id).ToList();
    var feedbacks = await _feedbackRepo.GetByOrderIdsAsync(orderIds);
    var feedbackByOrderId = feedbacks.ToDictionary(f => f.OrderId);

    IReadOnlyList<GetOrdersResponse> enriched = ordersResult.Value
      .Select(o =>
      {
        if (!feedbackByOrderId.TryGetValue(o.Id, out var fb))
        {
          return o;
        }

        return o with
        {
          HasFeedback = true,
          Feedback = new OrderFeedbackSummaryDto(fb.Id, fb.Score, fb.Comment, fb.CreatedAt)
        };
      })
      .ToList()
      .AsReadOnly();

    return Result.Success(enriched);
  }
}
