using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;

public class CreateDailyMenuHandler : ICommandHandler<CreateDailyMenuCommand, CreateDailyMenuResponse>
{
  private readonly IDailyMenuRepository _repo;
  private readonly ILogger<CreateDailyMenuHandler> _logger;
  private readonly ICanteenClock _clock;

  public CreateDailyMenuHandler(IDailyMenuRepository repo, ILogger<CreateDailyMenuHandler> logger, ICanteenClock clock)
  {
    _repo = repo;
    _logger = logger;
    _clock = clock;
  }

  public async Task<Result<CreateDailyMenuResponse>> HandleAsync(CreateDailyMenuCommand command)
  {
    _logger.LogInformation("Creating Daily Menu for date: {date}", command.Date);
    Guid newId = Guid.NewGuid();
    var today = _clock.Today();
    var result = DailyMenu.Create(newId, command.Date, today);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to create and save daily menu to repo: {Message}", result.Error!.Message);
      return Result.Failure<CreateDailyMenuResponse>(result.Error!);
    }

    var dailyMenu = result.Value;
    var addResult = await _repo.AddAsync(dailyMenu);
    if (addResult.IsFailure)
    {
      _logger.LogWarning("Failed to create and save daily menu: {Message}", addResult.Error!.Message);
      return Result.Failure<CreateDailyMenuResponse>(addResult.Error!);
    }

    _logger.LogInformation("Successfully created and saved Daily Menu");

    var response = new CreateDailyMenuResponse(newId);
    return Result.Success(response);
  }
}
