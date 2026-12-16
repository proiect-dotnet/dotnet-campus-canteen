using System.Globalization;
using System.Text;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.StockAlerts;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.StockAlerts.GetShoppingList;

/// <summary>Date: 1..14 days ahead (default tomorrow). MarginPercent: 0..100 (default StockAlerts:ShoppingListMarginPercent).</summary>
public record GetShoppingListQuery(DateOnly? Date, int? MarginPercent);

public record ShoppingListLineDto(
  Ingredient Ingredient,
  int Needed,
  int NeededWithMargin,
  int InStock,
  int ToBuy,
  decimal UnitPrice,
  decimal EstimatedCost);

/// <summary>
/// What to buy for one day: forecast for that day minus portions already ordered, plus a margin, minus the
/// CURRENT stock. Each day is computed on its own (the stock is not "used up" by the days before it).
/// </summary>
public record GetShoppingListResponse(
  DateOnly Date,
  int MarginPercent,
  bool UsesPublishedMenu,
  int MenuItemCount,
  int PredictedPortions,
  int OrderedPortions,
  decimal TotalEstimatedCost,
  IReadOnlyList<ShoppingListLineDto> Items);

public class GetShoppingListHandler : IQueryHandler<GetShoppingListQuery, GetShoppingListResponse>
{
  private readonly IStockDemandService _demand;
  private readonly IStockRepository _stockRepo;
  private readonly StockAlertOptions _options;
  private readonly ILogger<GetShoppingListHandler> _logger;

  public GetShoppingListHandler(
    IStockDemandService demand,
    IStockRepository stockRepo,
    IOptions<StockAlertOptions> options,
    ILogger<GetShoppingListHandler> logger)
  {
    _demand = demand;
    _stockRepo = stockRepo;
    _options = options.Value;
    _logger = logger;
  }

  public async Task<Result<GetShoppingListResponse>> HandleAsync(GetShoppingListQuery query)
  {
    var margin = query.MarginPercent ?? _options.GetEffectiveShoppingListMarginPercent();
    if (margin < ShoppingListCalculator.MinMarginPercent || margin > ShoppingListCalculator.MaxMarginPercent)
    {
      var error = new Error(
        "InvalidShoppingListMargin",
        $"Margin must be between {ShoppingListCalculator.MinMarginPercent} and {ShoppingListCalculator.MaxMarginPercent} percent | Provided MarginPercent: {margin}");
      _logger.LogWarning("Invalid shopping list margin {Margin}: {Message}", margin, error.Message);
      return Result.Failure<GetShoppingListResponse>(error);
    }

    var date = query.Date ?? _demand.NextForecastDay();
    var demandResult = await _demand.GetDemandAsync(date);
    if (demandResult.IsFailure)
    {
      _logger.LogWarning("Invalid shopping list date {Date}: {Message}", date, demandResult.Error!.Message);
      return Result.Failure<GetShoppingListResponse>(demandResult.Error!);
    }

    var demand = demandResult.Value;
    var lines = ShoppingListCalculator.Build(demand.Needs, demand.Stock, await _stockRepo.GetAllPricesAsync(), margin)
      .Select(l => new ShoppingListLineDto(l.Ingredient, l.Needed, l.NeededWithMargin, l.InStock, l.ToBuy, l.UnitPrice, l.EstimatedCost))
      .ToList();

    _logger.LogInformation("Built shopping list for {Date} with margin {Margin}%: {Count} ingredients to buy", date, margin, lines.Count(l => l.ToBuy > 0));
    return Result.Success(new GetShoppingListResponse(
      date,
      margin,
      demand.UsesPublishedMenu,
      demand.MenuItemCount,
      demand.PredictedPortions,
      demand.OrderedPortions,
      lines.Sum(l => l.EstimatedCost),
      lines));
  }
}

public static class ShoppingListCsv
{
  public const string ContentType = "text/csv; charset=utf-8";

  /// <summary>
  /// RFC 4180 CSV (comma, invariant decimal point), UTF-8 with BOM so spreadsheet apps show the diacritics.
  /// Every value is a number or an enum name, so no cell can start a formula.
  /// </summary>
  public static byte[] Write(GetShoppingListResponse list)
  {
    var csv = new StringBuilder();
    csv.Append("Ingredient,Necesar,Necesar cu marjă,În stoc,De cumpărat,Preț unitar,Cost estimat\r\n");
    foreach (var l in list.Items)
    {
      csv.Append(CultureInfo.InvariantCulture,
        $"{l.Ingredient},{l.Needed},{l.NeededWithMargin},{l.InStock},{l.ToBuy},{l.UnitPrice:0.00},{l.EstimatedCost:0.00}\r\n");
    }

    var preamble = Encoding.UTF8.GetPreamble();
    var body = Encoding.UTF8.GetBytes(csv.ToString());
    return [.. preamble, .. body];
  }

  public static string FileName(DateOnly date) => $"lista-cumparaturi-{date:yyyy-MM-dd}.csv";
}

public class GetShoppingListEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
    group.MapGet("/csv", HandleCsv);
  }

  private static async Task<Results<Ok<GetShoppingListResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    DateOnly? date,
    int? marginPercent,
    IQueryHandler<GetShoppingListQuery, GetShoppingListResponse> handler)
  {
    var result = await handler.HandleAsync(new GetShoppingListQuery(date, marginPercent));
    return result.IsFailure
      ? result.Error!.ToHttpResult<Ok<GetShoppingListResponse>>()
      : TypedResults.Ok(result.Value);
  }

  private static async Task<Results<FileContentHttpResult, BadRequest<string>, NotFound<string>, Conflict<string>>> HandleCsv(
    DateOnly? date,
    int? marginPercent,
    IQueryHandler<GetShoppingListQuery, GetShoppingListResponse> handler)
  {
    var result = await handler.HandleAsync(new GetShoppingListQuery(date, marginPercent));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<FileContentHttpResult>();
    }

    return TypedResults.File(ShoppingListCsv.Write(result.Value), ShoppingListCsv.ContentType, ShoppingListCsv.FileName(result.Value.Date));
  }
}
