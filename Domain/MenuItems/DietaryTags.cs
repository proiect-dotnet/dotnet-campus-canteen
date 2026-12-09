using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.MenuItems;

public static class DietaryTags
{
  public const string Post = "Post";
  public const string Vegan = "Vegan";
  public const string Vegetarian = "Vegetarian";
  public const string DairyFree = "Fără lactoză";
  public const string GlutenFree = "Fără gluten";

  public static readonly IReadOnlyList<string> Allowed =
  [
    Post,
    Vegan,
    Vegetarian,
    DairyFree,
    GlutenFree,
  ];

  private static readonly IReadOnlyDictionary<string, string> CanonicalMap =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["Post"] = Post,
      ["Vegan"] = Vegan,
      ["Vegetarian"] = Vegetarian,
      ["Fără lactoză"] = DairyFree,
      ["Fara lactoza"] = DairyFree,
      ["DairyFree"] = DairyFree,
      ["Fără gluten"] = GlutenFree,
      ["Fara gluten"] = GlutenFree,
      ["GlutenFree"] = GlutenFree,
    };

  public static Result<IReadOnlyCollection<string>> NormalizeAndValidate(IEnumerable<string>? tags)
  {
    if (tags is null)
    {
      return Result.Success<IReadOnlyCollection<string>>([]);
    }

    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var normalized = new List<string>();

    foreach (var raw in tags)
    {
      var trimmed = raw?.Trim() ?? string.Empty;
      if (string.IsNullOrEmpty(trimmed) || !CanonicalMap.TryGetValue(trimmed, out var canonical))
      {
        return Result.Failure<IReadOnlyCollection<string>>(
          new Error(
            "InvalidDietaryTag",
            $"Invalid dietary tag '{raw}'. Allowed values: {string.Join(", ", Allowed)}."));
      }

      if (seen.Add(canonical))
      {
        normalized.Add(canonical);
      }
    }

    return Result.Success<IReadOnlyCollection<string>>(normalized.AsReadOnly());
  }
}
