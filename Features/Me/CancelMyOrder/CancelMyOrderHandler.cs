using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.CancelOrder;

namespace dotnet_campus_canteen.Features.Me.CancelMyOrder;

public class CancelMyOrderHandler : ICommandHandler<CancelMyOrderCommand, CancelOrderResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly ICommandHandler<CancelOrderCommand, CancelOrderResponse> _inner;
  private readonly ILogger<CancelMyOrderHandler> _logger;

  public CancelMyOrderHandler(
      IStudentAccountRepository accountRepo,
      IOrderRepository orderRepo,
      ICommandHandler<CancelOrderCommand, CancelOrderResponse> inner,
      ILogger<CancelMyOrderHandler> logger)
  {
    _accountRepo = accountRepo;
    _orderRepo = orderRepo;
    _inner = inner;
    _logger = logger;
  }

  public async Task<Result<CancelOrderResponse>> HandleAsync(CancelMyOrderCommand command)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(command.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot cancel Order {Id} for the current account: {Message}", command.Id, studentId.Error!.Message);
      return Result.Failure<CancelOrderResponse>(studentId.Error!);
    }

    var owned = await _orderRepo.EnsureOwnOrderAsync(studentId.Value, command.Id);
    if (owned.IsFailure)
    {
      _logger.LogWarning("Cannot cancel Order {Id} for the current account: {Message}", command.Id, owned.Error!.Message);
      return Result.Failure<CancelOrderResponse>(owned.Error!);
    }

    return await _inner.HandleAsync(new CancelOrderCommand(command.Id));
  }
}
