using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.GetOrderById;
using dotnet_campus_canteen.Features.Orders.GetOrders;

namespace dotnet_campus_canteen.Features.Me.GetMyOrderById;

public class GetMyOrderByIdHandler : IQueryHandler<GetMyOrderByIdQuery, GetOrderByIdResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly IQueryHandler<GetOrderByIdQuery, GetOrderByIdResponse> _inner;
  private readonly ILogger<GetMyOrderByIdHandler> _logger;
  private readonly IOrderFeedbackRepository? _feedbackRepo;

  public GetMyOrderByIdHandler(
      IStudentAccountRepository accountRepo,
      IOrderRepository orderRepo,
      IQueryHandler<GetOrderByIdQuery, GetOrderByIdResponse> inner,
      ILogger<GetMyOrderByIdHandler> logger,
      IOrderFeedbackRepository? feedbackRepo = null)
  {
    _accountRepo = accountRepo;
    _orderRepo = orderRepo;
    _inner = inner;
    _logger = logger;
    _feedbackRepo = feedbackRepo;
  }

  public async Task<Result<GetOrderByIdResponse>> HandleAsync(GetMyOrderByIdQuery query)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot read Order {Id} for the current account: {Message}", query.Id, studentId.Error!.Message);
      return Result.Failure<GetOrderByIdResponse>(studentId.Error!);
    }

    var owned = await _orderRepo.EnsureOwnOrderAsync(studentId.Value, query.Id);
    if (owned.IsFailure)
    {
      _logger.LogWarning("Cannot read Order {Id} for the current account: {Message}", query.Id, owned.Error!.Message);
      return Result.Failure<GetOrderByIdResponse>(owned.Error!);
    }

    var result = await _inner.HandleAsync(new GetOrderByIdQuery(query.Id));
    if (result.IsFailure || _feedbackRepo is null)
    {
      return result;
    }

    var fb = await _feedbackRepo.GetByOrderIdAsync(query.Id);
    if (fb is null)
    {
      return result;
    }

    return Result.Success(result.Value with
    {
      HasFeedback = true,
      Feedback = new OrderFeedbackSummaryDto(fb.Id, fb.Score, fb.Comment, fb.CreatedAt)
    });
  }
}
