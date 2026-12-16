using dotnet_campus_canteen.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure.Settings;

/// <summary>
/// EF Core implementation of <see cref="ISettingsStore"/> backed by the AppSettings table.
/// The write path for runtime overrides. Reads here are only used by the admin handlers for
/// reporting default-vs-overridden; the live overlay that feeds IOptionsSnapshot reads through
/// <see cref="SettingsStoreConfigurationProvider"/> instead.
/// </summary>
public sealed class SqliteSettingsStore : ISettingsStore
{
  private readonly CampusCanteenDbContext _db;
  private readonly TimeProvider _timeProvider;

  public SqliteSettingsStore(CampusCanteenDbContext db, TimeProvider timeProvider)
  {
    _db = db;
    _timeProvider = timeProvider;
  }

  public async Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken cancellationToken = default)
  {
    var rows = await _db.AppSettings.AsNoTracking().ToListAsync(cancellationToken);
    return rows.ToDictionary(r => r.Key, r => r.Value, StringComparer.OrdinalIgnoreCase);
  }

  public async Task<Result> UpsertAsync(IReadOnlyDictionary<string, string> overrides, CancellationToken cancellationToken = default)
  {
    if (overrides.Count == 0)
    {
      return Result.Success();
    }

    try
    {
      var now = _timeProvider.GetUtcNow();
      var keys = overrides.Keys.ToList();
      var existing = await _db.AppSettings
        .Where(s => keys.Contains(s.Key))
        .ToDictionaryAsync(s => s.Key, cancellationToken);

      foreach (var (key, value) in overrides)
      {
        if (existing.TryGetValue(key, out var row))
        {
          row.Value = value;
          row.UpdatedAt = now;
        }
        else
        {
          _db.AppSettings.Add(new AppSetting { Key = key, Value = value, UpdatedAt = now });
        }
      }

      await _db.SaveChangesAsync(cancellationToken);
      return Result.Success();
    }
    catch (DbUpdateException ex)
    {
      // Surface a controlled failure instead of letting the exception escape to a 500, matching
      // the other SQLite repositories in this codebase.
      return Result.Failure(new Error("DatabaseError", $"Failed to persist settings: {ex.Message}"));
    }
  }
}
