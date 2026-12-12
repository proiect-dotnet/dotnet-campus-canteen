using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Allergens;

public static class CustomAllergenRules
{
  public const int MinLength = 2;
  public const int MaxLength = 40;

  public static Result<IReadOnlyCollection<string>> NormalizeAndValidate(IEnumerable<string>? rawAllergens)
  {
    if (rawAllergens is null)
    {
      return Result.Success<IReadOnlyCollection<string>>([]);
    }

    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var normalized = new List<string>();

    foreach (var raw in rawAllergens)
    {
      var cleaned = NormalizeSingle(raw);
      if (cleaned.Length < MinLength || cleaned.Length > MaxLength)
      {
        return Result.Failure<IReadOnlyCollection<string>>(
          new Error(
            "InvalidCustomAllergen",
            $"Custom allergen '{cleaned}' must be between {MinLength} and {MaxLength} characters."));
      }

      if (seen.Add(cleaned))
      {
        normalized.Add(cleaned);
      }
    }

    return Result.Success<IReadOnlyCollection<string>>(normalized.AsReadOnly());
  }

  public static string NormalizeSingle(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return string.Empty;
    }

    return string.Join(' ', raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
  }
}
