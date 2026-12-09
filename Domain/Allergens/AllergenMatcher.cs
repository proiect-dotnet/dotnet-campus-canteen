using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Students;

namespace dotnet_campus_canteen.Domain.Allergens;

/// <summary>
/// Matches a student's standard and custom allergies against a menu item's
/// ingredient-derived, explicit, and custom allergens (case-insensitively).
/// </summary>
public static class AllergenMatcher
{
  public static IReadOnlyList<string> FindConflicts(
    Student student,
    MenuItem menuItem,
    IEnumerable<Ingredient>? removedIngredients = null)
  {
    ArgumentNullException.ThrowIfNull(student);
    ArgumentNullException.ThrowIfNull(menuItem);

    var itemStandard = menuItem.GetAllergens(removedIngredients);
    var studentCustom = new HashSet<string>(student.CustomAllergies, StringComparer.OrdinalIgnoreCase);
    var studentStandardNames = new HashSet<string>(
      student.Allergies.Select(a => a.ToString()),
      StringComparer.OrdinalIgnoreCase);

    var conflicts = new List<string>();
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var allergen in itemStandard)
    {
      var name = allergen.ToString();
      if ((student.Allergies.Contains(allergen) || studentCustom.Contains(name)) && seen.Add(name))
      {
        conflicts.Add(name);
      }
    }

    foreach (var custom in menuItem.CustomAllergens)
    {
      if ((studentCustom.Contains(custom) || studentStandardNames.Contains(custom)) && seen.Add(custom))
      {
        conflicts.Add(custom);
      }
    }

    return conflicts.AsReadOnly();
  }
}
