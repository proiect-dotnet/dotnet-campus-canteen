using System.Text.Json;
using dotnet_campus_canteen.Features.Admin.Settings;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure.Settings;

/// <summary>
/// Applies runtime int[] overrides for DataSeeding AFTER the normal configuration binding.
///
/// The .NET configuration binder reads arrays from indexed child keys and APPENDS/merges them by
/// index, so a stored override cannot cleanly REPLACE a differently-sized appsettings default via
/// ordinary config layering. Instead, the settings store writes each array override as a single
/// JSON string under its config key (e.g. "DataSeeding:LunchHours" = "[11,12]"); this post-configure
/// step reads that JSON string from the effective configuration and replaces the bound array
/// wholesale. Runs on every IOptionsSnapshot resolve, so a saved override takes effect per request.
/// </summary>
public sealed class DataSeedingOverlayPostConfigure : IPostConfigureOptions<DataSeedingOptions>
{
  private readonly IConfiguration _configuration;

  public DataSeedingOverlayPostConfigure(IConfiguration configuration) => _configuration = configuration;

  public void PostConfigure(string? name, DataSeedingOptions options)
  {
    Apply(SettingsCatalog.LunchHours.Key, v => options.LunchHours = v);
    Apply(SettingsCatalog.DinnerHours.Key, v => options.DinnerHours = v);
    Apply(SettingsCatalog.SlotMinutes.Key, v => options.SlotMinutes = v);
  }

  private void Apply(string key, Action<int[]> set)
  {
    // Only treat the value as an override when it is the JSON-array form the store writes.
    // (appsettings.json contributes indexed children, whose parent value is null here.)
    var raw = _configuration[key];
    if (string.IsNullOrWhiteSpace(raw) || !raw.TrimStart().StartsWith('['))
    {
      return;
    }

    try
    {
      var parsed = JsonSerializer.Deserialize<int[]>(raw);
      if (parsed is { Length: > 0 })
      {
        set(parsed);
      }
    }
    catch (JsonException)
    {
      // Malformed override: leave the bound value untouched.
    }
  }
}
