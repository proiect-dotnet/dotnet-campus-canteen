using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public class GetMenuItemsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetMenuItemsResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      bool? onlyAvailable,
      string? excludeAllergens,
      string? dietaryTag,
      [FromServices] IQueryHandler<GetMenuItemsQuery, IReadOnlyList<GetMenuItemsResponse>> handler
      )
  {
    List<Allergen>? parsedAllergens = null;
    if (!string.IsNullOrWhiteSpace(excludeAllergens))
    {
      parsedAllergens = [];
      foreach (var token in excludeAllergens.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
      {
        if (!Enum.TryParse<Allergen>(token, ignoreCase: true, out var allergen) || !Enum.IsDefined(allergen))
        {
          return TypedResults.BadRequest($"Invalid allergen '{token}'.");
        }
        parsedAllergens.Add(allergen);
      }
    }

    var result = await handler.HandleAsync(new GetMenuItemsQuery(onlyAvailable, parsedAllergens, dietaryTag));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetMenuItemsResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
