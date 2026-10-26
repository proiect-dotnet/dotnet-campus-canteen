using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;

public class CreateDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateDailyMenuResponse>, BadRequest<string>>> Handle(
      CreateDailyMenuRequest request,
      IDailyMenuRepository repo,
      ILogger<CreateDailyMenuEndpoint> logger
      )
  {
    logger.LogInformation("Creating Daily Menu for date: {date}", request.Date);
    Guid newId = Guid.NewGuid();
    var result = DailyMenu.Create(newId, request.Date);
    if (result.IsFailure)
    {
      logger.LogWarning("Failed to create and save daily menu to repo");
      return TypedResults.BadRequest(result.Error!.Message);
    }

    var dailyMenu = result.Value;
    var addResult = await repo.AddAsync(dailyMenu);
    if (addResult.IsFailure)
    {
      logger.LogWarning("Failed to create and save daily menu: {Message}", addResult.Error!.Message);
      return TypedResults.BadRequest(addResult.Error!.Message);
    }

    logger.LogInformation("Successfully created and saved Daily Menu");

    var response = new CreateDailyMenuResponse(newId);
    return TypedResults.Created($"/api/v1/dailymenus/{newId}", response);
  }
}
