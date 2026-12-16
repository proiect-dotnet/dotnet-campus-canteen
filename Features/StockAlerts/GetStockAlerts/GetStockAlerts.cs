using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.StockAlerts.GetStockAlerts;

public record GetStockAlertsQuery;

/// <summary>Read-only: the current level of every ingredient. Sends nothing and changes nothing.</summary>
public class GetStockAlertsHandler : IQueryHandler<GetStockAlertsQuery, StockAlertsResponse>
{
  private readonly IStockAlertEvaluator _evaluator;
  private readonly ILogger<GetStockAlertsHandler> _logger;

  public GetStockAlertsHandler(IStockAlertEvaluator evaluator, ILogger<GetStockAlertsHandler> logger)
  {
    _evaluator = evaluator;
    _logger = logger;
  }

  public async Task<Result<StockAlertsResponse>> HandleAsync(GetStockAlertsQuery query)
  {
    _logger.LogInformation("Evaluating stock alerts");
    var result = await _evaluator.EvaluateAsync();
    return result.IsFailure
      ? Result.Failure<StockAlertsResponse>(result.Error!)
      : Result.Success(result.Value.Response);
  }
}

public class GetStockAlertsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<StockAlertsResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    IQueryHandler<GetStockAlertsQuery, StockAlertsResponse> handler)
  {
    var result = await handler.HandleAsync(new GetStockAlertsQuery());
    return result.IsFailure
      ? result.Error!.ToHttpResult<Ok<StockAlertsResponse>>()
      : TypedResults.Ok(result.Value);
  }
}
