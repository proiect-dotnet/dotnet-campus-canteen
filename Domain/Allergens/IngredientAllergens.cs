using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.Allergens;

public static class IngredientAllergens
{
  private static readonly IReadOnlyDictionary<Ingredient, IReadOnlyCollection<Allergen>> Map =
    new Dictionary<Ingredient, IReadOnlyCollection<Allergen>>
    {
      [Ingredient.Bread] = [Allergen.Gluten],
      [Ingredient.Bun] = [Allergen.Gluten],
      [Ingredient.Cheese] = [Allergen.Dairy],
      [Ingredient.Egg] = [Allergen.Eggs],
      [Ingredient.Mayo] = [Allergen.Eggs, Allergen.Mustard]
    };

  public static IReadOnlyCollection<Allergen> GetAllergens(Ingredient ingredient)
  {
    return Map.TryGetValue(ingredient, out var allergens) ? allergens : [];
  }

  public static IReadOnlyCollection<Allergen> GetAllergens(
    IEnumerable<Ingredient> ingredients,
    IEnumerable<Allergen>? explicitAllergens = null)
  {
    var result = new HashSet<Allergen>();

    foreach (var ingredient in ingredients)
    {
      if (Map.TryGetValue(ingredient, out var allergens))
      {
        foreach (var allergen in allergens)
        {
          result.Add(allergen);
        }
      }
    }

    if (explicitAllergens is not null)
    {
      foreach (var allergen in explicitAllergens)
      {
        result.Add(allergen);
      }
    }

    return result.OrderBy(a => a).ToList().AsReadOnly();
  }
}
