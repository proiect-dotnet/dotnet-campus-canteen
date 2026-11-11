using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Stocks.UpdateStockCount;

public class UpdateStockCountHandler : ICommandHandler<UpdateStockCountCommand, UpdateStockCountResponse>
{
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<UpdateStockCountHandler> _logger;

  public UpdateStockCountHandler(IStockRepository stockRepo, ILogger<UpdateStockCountHandler> logger)
  {
    _stockRepo = stockRepo;
    _logger = logger;
  }

  public async Task<Result<UpdateStockCountResponse>> HandleAsync(UpdateStockCountCommand command)
  {
    _logger.LogInformation("Updating stock count for Ingredient {Ingredient} to {Quantity}", command.Ingredient, command.Quantity);

    if (!Enum.IsDefined(command.Ingredient))
    {
      var error = new Error("InvalidIngredient", $"Invalid ingredient value: {command.Ingredient}");
      _logger.LogWarning("Invalid ingredient value {Ingredient}: {Message}", command.Ingredient, error.Message);
      return Result.Failure<UpdateStockCountResponse>(error);
    }

    if (command.Quantity < 0)
    {
      var error = new Error("InvalidStockQuantity", $"Can't set stock count to a negative value | Provided Quantity: {command.Quantity}");
      _logger.LogWarning("Failed to update stock count for Ingredient {Ingredient}: {Message}", command.Ingredient, error.Message);
      return Result.Failure<UpdateStockCountResponse>(error);
    }

    await _stockRepo.SetStockAsync(command.Ingredient, command.Quantity);

    _logger.LogInformation("Successfully updated stock count for Ingredient {Ingredient} to {Quantity}", command.Ingredient, command.Quantity);
    return Result.Success(new UpdateStockCountResponse(command.Ingredient, command.Quantity));
  }
}
