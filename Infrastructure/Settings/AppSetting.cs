namespace dotnet_campus_canteen.Infrastructure.Settings;

/// <summary>
/// A single runtime override for an operational configuration value. One row per
/// config key (for example "Orders:OrderCutoffHour"). An absent key means
/// "use the appsettings.json value"; a present row overlays that default.
/// Values are stored as strings: scalars verbatim (e.g. "11", "true") and
/// arrays as JSON (e.g. "[11,12,13]"), so a key maps 1:1 to a config key.
/// </summary>
public class AppSetting
{
  /// <summary>The namespaced config key, e.g. "Orders:OrderCutoffHour". Primary key.</summary>
  public string Key { get; set; } = string.Empty;

  /// <summary>The stored override value as a string (scalar verbatim or JSON array).</summary>
  public string Value { get; set; } = string.Empty;

  /// <summary>When this override was last written.</summary>
  public DateTimeOffset UpdatedAt { get; set; }
}
