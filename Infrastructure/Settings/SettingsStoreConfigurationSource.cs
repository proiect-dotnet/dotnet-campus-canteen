using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace dotnet_campus_canteen.Infrastructure.Settings;

/// <summary>
/// A configuration source that overlays the runtime overrides stored in the SQLite
/// "AppSettings" table on top of the values already loaded from appsettings.json.
///
/// Added LAST to the configuration builder, so a stored key (e.g. "Orders:OrderCutoffHour")
/// wins over the same key in appsettings.json. An absent key is simply not contributed, so
/// the appsettings.json default remains in effect (overlay semantics).
///
/// Live editing without a restart: after the admin PUT persists new rows it calls
/// <see cref="SettingsReloadSignal.Trigger"/>, which raises this provider's reload token.
/// <see cref="Microsoft.Extensions.Options.IOptionsSnapshot{T}"/> consumers then re-bind the
/// effective configuration on their next (scoped, per-request) resolve.
/// </summary>
public sealed class SettingsStoreConfigurationSource : IConfigurationSource
{
  private readonly Func<string?> _connectionStringAccessor;
  private readonly SettingsReloadSignal _reloadSignal;

  public SettingsStoreConfigurationSource(Func<string?> connectionStringAccessor, SettingsReloadSignal reloadSignal)
  {
    _connectionStringAccessor = connectionStringAccessor;
    _reloadSignal = reloadSignal;
  }

  public IConfigurationProvider Build(IConfigurationBuilder builder) =>
    new SettingsStoreConfigurationProvider(_connectionStringAccessor, _reloadSignal);
}

/// <summary>
/// A process-wide signal used to tell every <see cref="SettingsStoreConfigurationProvider"/>
/// to re-read the AppSettings table. Registered as a singleton; the PUT handler calls
/// <see cref="Trigger"/> after a successful save.
/// </summary>
public sealed class SettingsReloadSignal
{
  private readonly List<Action> _listeners = new();
  private readonly object _gate = new();

  public void Register(Action listener)
  {
    lock (_gate)
    {
      _listeners.Add(listener);
    }
  }

  public void Trigger()
  {
    Action[] snapshot;
    lock (_gate)
    {
      snapshot = _listeners.ToArray();
    }

    foreach (var listener in snapshot)
    {
      listener();
    }
  }
}

internal sealed class SettingsStoreConfigurationProvider : ConfigurationProvider
{
  private readonly Func<string?> _connectionStringAccessor;

  public SettingsStoreConfigurationProvider(Func<string?> connectionStringAccessor, SettingsReloadSignal reloadSignal)
  {
    _connectionStringAccessor = connectionStringAccessor;
    reloadSignal.Register(ReloadFromStore);
  }

  public override void Load() => ReloadFromStore();

  private void ReloadFromStore()
  {
    var connectionString = _connectionStringAccessor();
    var raw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    if (!string.IsNullOrWhiteSpace(connectionString))
    {
      try
      {
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        // The table may not exist yet (first boot before migrations run). Treat any read
        // failure as "no overrides" so startup never depends on the overlay table existing.
        using var tableCheck = connection.CreateCommand();
        tableCheck.CommandText =
          "SELECT name FROM sqlite_master WHERE type='table' AND name='AppSettings';";
        var tableExists = tableCheck.ExecuteScalar() is not null;

        if (tableExists)
        {
          using var command = connection.CreateCommand();
          command.CommandText = "SELECT Key, Value FROM AppSettings;";
          using var reader = command.ExecuteReader();
          while (reader.Read())
          {
            raw[reader.GetString(0)] = reader.GetString(1);
          }
        }
      }
      catch (SqliteException)
      {
        // Store unavailable: fall back to appsettings.json defaults (empty overlay).
        raw.Clear();
      }
    }

    Data = raw.ToDictionary(kv => kv.Key, kv => (string?)kv.Value, StringComparer.OrdinalIgnoreCase);
    OnReload();
  }
}
