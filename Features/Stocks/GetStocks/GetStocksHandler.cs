using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Stocks.GetStocks;

public class GetStocksHandler : IQueryHandler<GetStocksQuery, IReadOnlyList<StockDto>>
{
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<GetStocksHandler> _logger;

  public GetStocksHandler(IStockRepository stockRepo, ILogger<GetStocksHandler> logger)
  {
    _stockRepo = stockRepo;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<StockDto>>> HandleAsync(GetStocksQuery query)
  {
    _logger.LogInformation("Fetching stocks");

    var allStocks = await _stockRepo.GetAllStocksAsync();
    var allPrices = await _stockRepo.GetAllPricesAsync();

    var list = new List<StockDto>();
    if (query.Ingredient.HasValue)
    {
      var ing = query.Ingredient.Value;
      var qty = allStocks.TryGetValue(ing, out var q) ? q : 0;
      var price = allPrices.TryGetValue(ing, out var p) ? p : 0m;
      list.Add(new StockDto(ing, qty, price));
    }
    else
    {
      foreach (var (ing, qty) in allStocks)
      {
        var price = allPrices.TryGetValue(ing, out var p) ? p : 0m;
        list.Add(new StockDto(ing, qty, price));
      }
    }

    _logger.LogInformation("Successfully fetched {Count} stock items", list.Count);
    return Result.Success<IReadOnlyList<StockDto>>(list.AsReadOnly());
  }
}
