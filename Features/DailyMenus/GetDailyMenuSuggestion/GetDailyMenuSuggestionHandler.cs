using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.MenuSuggestions;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Feedback;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;

// Read-only: it suggests a menu for the cook and never creates or changes a DailyMenu or the stock.
public class GetDailyMenuSuggestionHandler : IQueryHandler<GetDailyMenuSuggestionQuery, GetDailyMenuSuggestionResponse>
{
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IDailyMenuRepository _dailyMenuRepo;
  private readonly IStockRepository _stockRepo;
  private readonly IDailyMenuSuggester _suggester;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<GetDailyMenuSuggestionHandler> _logger;
  private readonly IMenuItemRatingService? _ratingService;

  public GetDailyMenuSuggestionHandler(
      IMenuItemRepository menuItemRepo,
      IDailyMenuRepository dailyMenuRepo,
      IStockRepository stockRepo,
      IDailyMenuSuggester suggester,
      TimeProvider timeProvider,
      ILogger<GetDailyMenuSuggestionHandler> logger,
      IMenuItemRatingService? ratingService = null)
  {
    _menuItemRepo = menuItemRepo;
    _dailyMenuRepo = dailyMenuRepo;
    _stockRepo = stockRepo;
    _suggester = suggester;
    _timeProvider = timeProvider;
    _logger = logger;
    _ratingService = ratingService;
  }

  public async Task<Result<GetDailyMenuSuggestionResponse>> HandleAsync(GetDailyMenuSuggestionQuery query)
  {
    // Same "today" as the order history provider, whose last day is today.
    var today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
    var date = query.Date ?? DateOnly.FromDayNumber(today.DayNumber + 1);
    var size = query.Size ?? DailyMenuSuggestionLimits.DefaultSize;
    _logger.LogInformation("Suggesting a DailyMenu of {Size} menu items for date {Date}", size, date);

    var sizeValidation = DailyMenuSuggestionLimits.ValidateSize(size);
    if (sizeValidation.IsFailure)
    {
      _logger.LogWarning("Invalid suggestion size {Size}: {Message}", size, sizeValidation.Error!.Message);
      return Result.Failure<GetDailyMenuSuggestionResponse>(sizeValidation.Error!);
    }

    var dateValidation = DailyMenuSuggestionLimits.ValidateDate(date, today);
    if (dateValidation.IsFailure)
    {
      _logger.LogWarning("Invalid suggestion date {Date}: {Message}", date, dateValidation.Error!.Message);
      return Result.Failure<GetDailyMenuSuggestionResponse>(dateValidation.Error!);
    }

    var menuItems = await _menuItemRepo.GetAllAsync();
    if (menuItems.Count == 0)
    {
      _logger.LogWarning("No MenuItems found: there is nothing to suggest for {Date}: {Message}", date, "Menu catalog is empty");
    }

    var previousDayMenu = await _dailyMenuRepo.GetByDateAsync(DateOnly.FromDayNumber(date.DayNumber - 1));
    var input = new DailyMenuSuggestionInput(
      date,
      date.DayNumber - today.DayNumber,
      size,
      menuItems,
      await _stockRepo.GetAllStocksAsync(),
      previousDayMenu?.MenuItemIds ?? [],
      await RatingsAsync());

    var suggestion = _suggester.Suggest(input);
    var items = suggestion.Items
      .Select(item => new SuggestedMenuItemDto(item.MenuItemId, item.Name, item.PredictedPortions, item.Reason))
      .ToList();

    _logger.LogInformation("Successfully suggested {Count} menu items for {Date}", items.Count, date);
    return Result.Success(new GetDailyMenuSuggestionResponse(suggestion.Date, size, items));
  }

  // Optional student ratings: only dishes above FeedbackInsights:MinRatings get a (small) factor.
  // Without the service or without enough feedback this is null and the suggestion is unchanged.
  private async Task<IReadOnlyDictionary<Guid, MenuItemRatingAdjustment>?> RatingsAsync()
  {
    if (_ratingService is null)
    {
      return null;
    }

    var adjustments = MenuItemRatingAdjustment.FromInsights(await _ratingService.GetInsightsAsync(commentsPerItem: 0), _ratingService.Settings);
    return adjustments.Count == 0 ? null : adjustments;
  }
}
