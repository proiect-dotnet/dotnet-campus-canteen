using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Infrastructure.Settings;

/// <summary>
/// Read/write access to the runtime setting overrides persisted in SQLite. An absent key means
/// "no override" and the caller should fall back to the appsettings.json value.
/// </summary>
public interface ISettingsStore
{
  /// <summary>Returns all stored overrides keyed by their namespaced config key (e.g. "Orders:OrderCutoffHour").</summary>
  Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken cancellationToken = default);

  /// <summary>
  /// Upserts the given overrides (key -> value) and stamps UpdatedAt. Keys not present are left
  /// untouched. Returns a failure Result (never throws) when the write fails.
  /// </summary>
  Task<Result> UpsertAsync(IReadOnlyDictionary<string, string> overrides, CancellationToken cancellationToken = default);
}
