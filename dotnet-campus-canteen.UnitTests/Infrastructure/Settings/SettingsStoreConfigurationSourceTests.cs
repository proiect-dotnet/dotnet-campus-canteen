using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Infrastructure.Settings;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Infrastructure.Settings;

/// <summary>
/// Overlay-precedence unit tests for the runtime settings configuration source. A stored key wins
/// over the appsettings default; an absent key falls back to the default. The reload signal makes
/// a later-written override visible to IOptionsSnapshot without rebuilding configuration.
/// </summary>
public sealed class SettingsStoreConfigurationSourceTests : IDisposable
{
  private readonly SqliteConnection _connection;

  public SettingsStoreConfigurationSourceTests()
  {
    // Shared, named, in-memory DB kept alive by this open connection for the test's lifetime.
    var dbName = $"settings_src_{Guid.NewGuid():N}";
    _connection = new SqliteConnection($"DataSource={dbName};Mode=Memory;Cache=Shared");
    _connection.Open();
    CreateAppSettingsTable();
  }

  [Fact]
  public void Given_NoStoredOverride_When_BuildingConfiguration_Then_AppsettingsDefaultWins()
  {
    var config = BuildConfiguration(new SettingsReloadSignal());

    config["Orders:OrderCutoffHour"].Should().Be("10");
  }

  [Fact]
  public void Given_StoredOverride_When_BuildingConfiguration_Then_OverrideWinsOverDefault()
  {
    InsertOverride("Orders:OrderCutoffHour", "14");

    var config = BuildConfiguration(new SettingsReloadSignal());

    config["Orders:OrderCutoffHour"].Should().Be("14");
  }

  [Fact]
  public void Given_PartialOverride_When_BuildingConfiguration_Then_UnsetKeysKeepDefault()
  {
    InsertOverride("Orders:OrderCutoffHour", "14");

    var config = BuildConfiguration(new SettingsReloadSignal());

    config["Orders:OrderCutoffHour"].Should().Be("14");
    config["Orders:OrderCutoffMinute"].Should().Be("0"); // untouched default
  }

  [Fact]
  public void Given_OverrideWrittenAfterBuild_When_ReloadTriggered_Then_SnapshotSeesNewValue()
  {
    var signal = new SettingsReloadSignal();
    var config = BuildConfiguration(signal);

    var services = new ServiceCollection();
    services.Configure<OrdersOptions>(config.GetSection(OrdersOptions.SectionName));
    using var provider = services.BuildServiceProvider();

    using (var scope1 = provider.CreateScope())
    {
      scope1.ServiceProvider.GetRequiredService<IOptionsSnapshot<OrdersOptions>>().Value
        .OrderCutoffHour.Should().Be(10);
    }

    // Write a new override and signal a reload (what the admin PUT handler does).
    InsertOverride("Orders:OrderCutoffHour", "16");
    signal.Trigger();

    using (var scope2 = provider.CreateScope())
    {
      scope2.ServiceProvider.GetRequiredService<IOptionsSnapshot<OrdersOptions>>().Value
        .OrderCutoffHour.Should().Be(16);
    }
  }

  private IConfigurationRoot BuildConfiguration(SettingsReloadSignal signal)
  {
    var builder = new ConfigurationBuilder();
    builder.AddInMemoryCollection(new Dictionary<string, string?>
    {
      ["Orders:OrderCutoffHour"] = "10",
      ["Orders:OrderCutoffMinute"] = "0",
    });
    builder.Add(new SettingsStoreConfigurationSource(() => _connection.ConnectionString, signal));
    return builder.Build();
  }

  private void CreateAppSettingsTable()
  {
    using var cmd = _connection.CreateCommand();
    cmd.CommandText =
      "CREATE TABLE IF NOT EXISTS AppSettings (Key TEXT PRIMARY KEY, Value TEXT NOT NULL, UpdatedAt TEXT NOT NULL);";
    cmd.ExecuteNonQuery();
  }

  private void InsertOverride(string key, string value)
  {
    using var cmd = _connection.CreateCommand();
    cmd.CommandText =
      "INSERT INTO AppSettings (Key, Value, UpdatedAt) VALUES ($k, $v, $u) " +
      "ON CONFLICT(Key) DO UPDATE SET Value = $v, UpdatedAt = $u;";
    cmd.Parameters.AddWithValue("$k", key);
    cmd.Parameters.AddWithValue("$v", value);
    cmd.Parameters.AddWithValue("$u", DateTimeOffset.UtcNow.ToString("o"));
    cmd.ExecuteNonQuery();
  }

  public void Dispose() => _connection.Dispose();
}
