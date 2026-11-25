using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.DeleteOrder;

public class DeleteOrderHandler : ICommandHandler<DeleteOrderCommand>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<DeleteOrderHandler> _logger;

  public DeleteOrderHandler(IOrderRepository repo, ILogger<DeleteOrderHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result> HandleAsync(DeleteOrderCommand command)
  {
    _logger.LogInformation("Deleting Order with ID {Id}", command.Id);
    var deleteResult = await _repo.DeleteAsync(command.Id);
    if (deleteResult.IsFailure)
    {
      _logger.LogWarning("Failed to delete Order with ID {Id}: {Message}", command.Id, deleteResult.Error!.Message);
      return Result.Failure(deleteResult.Error!);
    }

    _logger.LogInformation("Successfully deleted Order with ID {Id}", command.Id);
    return Result.Success();
  }
}
