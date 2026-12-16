using System.Globalization;
using System.Text.Json;
using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Features.Admin.Settings;

/// <summary>
/// Validates proposed setting values against the centralized bounds in <see cref="SettingsCatalog"/>
/// and converts them to the string form persisted in the store (scalar verbatim, int[] as JSON).
/// Shared by the PUT handler and the FsCheck property tests so bounds never diverge.
/// </summary>
public static class SettingsValidator
{
  /// <summary>Validates a scalar int field against its bounds, returning the store string on success.</summary>
  public static Result<string> ValidateInt(SettingsCatalog.FieldSpec spec, int value)
  {
    if (spec.Bounds is { } bounds && !bounds.Contains(value))
    {
      return Result<string>.Failure(OutOfRange(spec, value.ToString(CultureInfo.InvariantCulture)));
    }

    return Result<string>.Success(value.ToString(CultureInfo.InvariantCulture));
  }

  /// <summary>Validates a bool field (no bounds), returning the store string on success.</summary>
  public static Result<string> ValidateBool(SettingsCatalog.FieldSpec spec, bool value) =>
    Result<string>.Success(value ? "true" : "false");

  /// <summary>
  /// Validates an int[] field: must be non-empty and every element within the per-element bounds.
  /// Returns the store string (compact JSON array) on success.
  /// </summary>
  public static Result<string> ValidateIntArray(SettingsCatalog.FieldSpec spec, IReadOnlyList<int> values)
  {
    if (values.Count == 0)
    {
      return Result<string>.Failure(new Error(
        $"InvalidSetting:{spec.Key}",
        $"{spec.Key} must contain at least one value."));
    }

    if (spec.Bounds is { } bounds)
    {
      foreach (var value in values)
      {
        if (!bounds.Contains(value))
        {
          return Result<string>.Failure(new Error(
            $"InvalidSetting:{spec.Key}",
            $"{spec.Key} values must be within [{bounds.Min}, {bounds.Max}]. Offending value: {value}."));
        }
      }
    }

    return Result<string>.Success(JsonSerializer.Serialize(values));
  }

  private static Error OutOfRange(SettingsCatalog.FieldSpec spec, string value) =>
    new(
      $"InvalidSetting:{spec.Key}",
      spec.Bounds is { } b
        ? $"{spec.Key} must be within [{b.Min}, {b.Max}]. Provided: {value}."
        : $"{spec.Key} is invalid. Provided: {value}.");
}
