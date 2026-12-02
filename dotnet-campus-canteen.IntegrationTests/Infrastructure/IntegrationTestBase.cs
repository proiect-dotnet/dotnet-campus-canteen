// Infrastructure/IntegrationTestBase.cs
using Microsoft.Extensions.DependencyInjection;
using dotnet_campus_canteen.Infrastructure;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Base class for integration tests. Each subclass gets its own factory
/// (and therefore its own isolated in-memory SQLite database) and an
/// HttpClient wired to the test host.
/// </summary>
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected CanteenWebApplicationFactory Factory { get; private set; } = null!;
    protected HttpClient Client { get; private set; } = null!;

    /// <summary>
    /// A client that authenticates as a Keycloak "student" (X-Test-Role: student).
    /// Lazily created so tests that never need auth do not pay for it.
    /// </summary>
    protected HttpClient StudentClient => _studentClient ??= Factory.CreateStudentClient();

    /// <summary>
    /// A client that authenticates as a Keycloak "kitchen-staff" (X-Test-Role: kitchen-staff).
    /// </summary>
    protected HttpClient KitchenClient => _kitchenClient ??= Factory.CreateKitchenClient();

    private HttpClient? _studentClient;
    private HttpClient? _kitchenClient;

    public async Task InitializeAsync()
    {
        Factory = new CanteenWebApplicationFactory();
        Client = Factory.CreateClient();

        // Create the database schema once for this test's database.
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        _studentClient?.Dispose();
        _kitchenClient?.Dispose();
        await Factory.DisposeAsync();
    }

    public sealed class DbScope : IDisposable
    {
        private readonly IServiceScope _scope;
        public CampusCanteenDbContext Db { get; }

        public DbScope(IServiceScope scope, CampusCanteenDbContext db)
        {
            _scope = scope;
            Db = db;
        }

        public void Dispose() => _scope.Dispose();
    }

    /// <summary>
    /// Opens a new EF Core scope to query the database for assertions.
    /// Dispose the returned scope when done.
    /// </summary>
    protected DbScope CreateDbScope()
    {
        var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        return new DbScope(scope, db);
    }
}
