using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.CreateOrder;

namespace dotnet_campus_canteen.Features.Me.CreateMyOrder;

public class CreateMyOrderHandler : ICommandHandler<CreateMyOrderCommand, CreateOrderResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly ICommandHandler<CreateOrderCommand, CreateOrderResponse> _createOrder;
  private readonly ILogger<CreateMyOrderHandler> _logger;

  public CreateMyOrderHandler(
      IStudentAccountRepository accountRepo,
      ICommandHandler<CreateOrderCommand, CreateOrderResponse> createOrder,
      ILogger<CreateMyOrderHandler> logger)
  {
    _accountRepo = accountRepo;
    _createOrder = createOrder;
    _logger = logger;
  }

  public async Task<Result<CreateOrderResponse>> HandleAsync(CreateMyOrderCommand command)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(command.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot place an order for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<CreateOrderResponse>(studentId.Error!);
    }

    return await _createOrder.HandleAsync(new CreateOrderCommand(
      studentId.Value, command.PickupWindow, command.Start, command.End, command.Lines, command.AcknowledgeAllergens, command.PaymentMethod, command.RewardCode));
  }
}
