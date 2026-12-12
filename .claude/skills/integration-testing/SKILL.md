---
name: integration-testing
description: >
  Generates integration tests for the dotnet-campus-canteen Minimal API using
  WebApplicationFactory<Program>, a real in-memory SQLite database with one
  connection kept open for each test's lifetime, and a fresh isolated database
  per test. Every test asserts the HTTP status code, the response body, and the
  database state. Covers at least one happy-path and one meaningful failure
  scenario per endpoint slice. Uses xUnit + FluentAssertions 7.* (Apache 2.0).
  Uses Given_When_Then test names and Arrange-Act-Assert layout.
  Never edits generated test code by hand — failures fix the skill, then regenerate.
  Records every prompt, skill change, and test result in PROMPTS.md.
---

# Integration Testing Skill

## 0 — Inspect Before Writing Anything

Read every source file listed below and record findings in PROMPTS.md **before**
creating any file. Never assume routes, status codes, request shapes, or
validation rules — derive them from the source.

### Files to read

| What | Where | What to extract |
|------|-------|-----------------|
| Entry point | `Program.cs` | Middleware order, service registrations, `MapEndpoints()` call, `InitializeDatabaseAsync(args)` call |
| DB bootstrap | `Infrastructure/DatabaseExtensions.cs` | Exact `IServiceCollection` extension method names and signatures |
| EF context | `Infrastructure/CampusCanteenDbContext.cs` | `DbSet<T>` names, `OnModelCreating` logic |
| EF config | `Infrastructure/Configurations/*.cs` | Table/column names, value converters, unique constraints |
| Repositories | `Infrastructure/Sqlite*.cs`, `Infrastructure/InMemory*.cs` | Which operations hit the DB vs. in-memory |
| Every endpoint | `Features/**/*Endpoint.cs` | HTTP method, route, request type + properties, response type + properties, all returned status codes |
| Domain entities | `Domain/**/*.cs` | Required fields, value objects, invariants, constructors |

### Record in PROMPTS.md after inspection

```markdown
### Inspection findings — integration-testing

#### Endpoint inventory
| Method | Route | Success code | Failure conditions and codes |
|--------|-------|-------------|------------------------------|
| POST   | /menu-items | 201 | 400 missing name |
| ...    | ...   | ...         | ... |

#### Domain rules affecting test data
- (list each rule, e.g. "Price must be > 0")

#### Open questions / concerns
- (list any ambiguities found in the source)
```

---

## 1 — Test Project Setup

Create the test project **only when asked to implement tests**. Do not add any
package to the main production project.

### 1.1 Project file

Create `dotnet-campus-canteen.Tests/dotnet-campus-canteen.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <Using Include="Xunit" />
    <Using Include="dotnet_campus_canteen.Domain.MenuItems" />
    <Using Include="dotnet_campus_canteen.Domain.Ingredients" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\dotnet-campus-canteen.csproj" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk"            Version="..." />
    <PackageReference Include="xunit"                             Version="..." />
    <PackageReference Include="xunit.runner.visualstudio"         Version="..." />
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing"  Version="..." />
    <!-- Must match the production EF Core version exactly -->
    <PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="10.0.14" />
    <!-- Pin to 7.* for Apache 2.0 licence -->
    <PackageReference Include="FluentAssertions"                  Version="7.*" />
  </ItemGroup>
</Project>
```

- Fill every `...` with the **latest stable** version compatible with `net10.0`.
- `Microsoft.EntityFrameworkCore.Sqlite` must be the **same version** as in the
  production project (currently `10.0.14`).
- `FluentAssertions` must be **`7.*`** (Apache 2.0 licence). Do not use 6.x or 8+.

### 1.2 Solution file

If no `.sln` file exists, create one and add both projects:

```
dotnet new sln -n dotnet-campus-canteen
dotnet sln add dotnet-campus-canteen.csproj
dotnet sln add dotnet-campus-canteen.Tests/dotnet-campus-canteen.Tests.csproj
```

---

## 2 — Expose `Program` to the Test Assembly

`Program.cs` uses top-level statements, so the compiler-generated `Program`
class is `internal` by default. `WebApplicationFactory<Program>` requires it to
be visible from the test assembly.

### Check first

Read the bottom of `Program.cs`. If `public partial class Program {}` is already
present, no change is needed. If an `[assembly: InternalsVisibleTo("...")]`
attribute already grants access, no change is needed.

### The only permitted change

If `Program` is not accessible, append **exactly one line** to the very end of
`Program.cs` — nothing else:

```csharp
public partial class Program {}
```

Record this change in PROMPTS.md with the reason. Do not reformat, restructure,
or make any other edit to `Program.cs` or any other production file.

---

## 3 — Test Infrastructure

### 3.1 Folder structure

```
dotnet-campus-canteen.Tests/
├── Infrastructure/
│   ├── CanteenWebApplicationFactory.cs
│   └── IntegrationTestBase.cs
├── Features/
│   ├── MenuItems/
│   │   ├── CreateMenuItemTests.cs
│   │   ├── GetMenuItemByIdTests.cs
│   │   └── ...
│   ├── DailyMenus/
│   │   ├── CreateDailyMenuTests.cs
│   │   ├── GetDailyMenuByIdTests.cs
│   │   └── ...
│   ├── Students/
│   └── Orders/
└── dotnet-campus-canteen.Tests.csproj
```

Test files mirror the `Features/` structure of the production project. One test
class per endpoint slice (e.g. `CreateMenuItemTests`, not `MenuItemTests`).

### 3.2 `CanteenWebApplicationFactory`

```csharp
// Infrastructure/CanteenWebApplicationFactory.cs
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using dotnet_campus_canteen.Infrastructure;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Boots the real application with an isolated, named, in-memory SQLite
/// database. The SqliteConnection is kept open for the factory's lifetime
/// so that the in-memory database is not destroyed between EF Core calls.
/// </summary>
public sealed class CanteenWebApplicationFactory : WebApplicationFactory<Program>, IAsyncDisposable
{
    // One open connection keeps the in-memory database alive for this test.
    private readonly SqliteConnection _keepAliveConnection;

    public CanteenWebApplicationFactory()
    {
        var dbName = $"test_{Guid.NewGuid():N}";
        _keepAliveConnection = new SqliteConnection(
            $"DataSource={dbName};Mode=Memory;Cache=Shared");
        _keepAliveConnection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            // Remove the production DbContext registration.
            var toRemove = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<CampusCanteenDbContext>))
                .ToList();
            foreach (var d in toRemove)
                services.Remove(d);

            // Point CampusCanteenDbContext at the same named in-memory SQLite database.
            // Cache=Shared lets EF Core open new connections to the same DB.
            services.AddDbContext<CampusCanteenDbContext>(options =>
                options.UseSqlite(_keepAliveConnection));
        });
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _keepAliveConnection.DisposeAsync();
    }
}
```

**Why one open connection?**
SQLite in-memory databases live only while at least one connection is open. The
`_keepAliveConnection` is opened in the constructor and closed only when the
factory is disposed (after the test finishes). EF Core opens its own connections
using `Cache=Shared`, which share the same in-memory database instance.

### 3.3 `IntegrationTestBase`

```csharp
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
```

**One factory per test class.** Because `IntegrationTestBase` implements
`IAsyncLifetime`, xUnit calls `InitializeAsync` before the first test and
`DisposeAsync` after the last test in the class. Every test class therefore
gets its own database. Tests within the same class share it — seed data
inserted in one test method will be visible in others. To avoid order
dependence, each test must set up its own required state in its Arrange block.

---

## 4 — Writing Tests

### 4.1 Naming

All test method names must follow the **Given_When_Then** pattern exactly:

```
Given_<precondition>_When_<action>_Then_<expected outcome>
```

Examples:
- `Given_NoMenuItems_When_GetAll_Then_Returns200WithEmptyList`
- `Given_ValidRequest_When_CreateMenuItem_Then_Returns201AndPersistsItem`
- `Given_NonExistentId_When_GetMenuItemById_Then_Returns404`
- `Given_DuplicateName_When_CreateMenuItem_Then_Returns409AndDatabaseUnchanged`

### 4.2 Structure — Arrange-Act-Assert

Separate the three sections with blank lines. Put a `// Arrange`, `// Act`,
and `// Assert` comment at the start of each section.

```csharp
[Fact]
public async Task Given_ValidRequest_When_CreateMenuItem_Then_Returns201AndPersistsItem()
{
    // Arrange
    var request = new { Name = "Pasta Bolognese", Price = 4.50m, Currency = Currency.EUR };

    // Act
    var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

    // Assert
    response.StatusCode.Should().Be(HttpStatusCode.Created);

    var body = await response.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
    body.Should().NotBeNull();
    body!.Name.Should().Be("Pasta Bolognese");
    body.Price.Should().Be(4.50m);

    using var dbScope = CreateDbScope();
    var db = dbScope.Db;
    var saved = await db.MenuItems.FindAsync(body.Id);
    saved.Should().NotBeNull();
    saved!.Name.Should().Be("Pasta Bolognese");
}
```

### 4.3 Rules — one per rule, no exceptions

| Rule | Detail |
|------|--------|
| One behavior per test | A test covers exactly one scenario. Split combined checks into separate methods. |
| Assert triple, always | Every test asserts (1) HTTP status code, (2) relevant response body fields, (3) database state (reads verify the DB was read correctly; writes verify the DB was written or was not written). |
| Failure paths assert DB unchanged | For any request that should fail, assert after the Act that the relevant table/row was not created, modified, or deleted. |
| No logic in tests | No `if`, `for`, `while`, `switch` inside a test method. Use `[Theory]` for variants. |
| No test-order dependence | Each test's Arrange block inserts all data it needs. No test assumes another has run first. |
| No mocking library | Do not use Moq, NSubstitute, or any mocking framework. Infrastructure is the real SQLite factory. |
| Real HTTP only | Never call a handler, repository, or use case directly. All calls go through `HttpClient`. |
| Use FluentAssertions 7.* | All assertions use FluentAssertions. Do not use `Assert.Equal`, `Assert.True`, or bare xUnit asserts. |
| Query-string parameters | When a query endpoint supports optional query-string parameters (e.g. `?onlyAvailable=true`), test the filtered path and verify both the response items and DB state. |
| Cascade side-effects | When a command handler has cascade effects on other aggregates (e.g. `DeleteMenuItem` cascades to remove references from `DailyMenus`), assert that the affected aggregates in the database are properly updated. |

### 4.4 Parameterized tests

Use `[Theory]` + `[InlineData]` when the same logic applies to several input
variants (e.g. blank, null, too long). Each `[InlineData]` row must represent
a meaningfully different scenario.

```csharp
[Theory]
[InlineData("")]
[InlineData("   ")]
[InlineData(null)]
public async Task Given_BlankName_When_CreateMenuItem_Then_Returns400AndDatabaseUnchanged(
    string? name)
{
    // Arrange
    var request = new { Name = name, Price = 4.50m, Currency = Currency.EUR };

    // Act
    var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

    // Assert
    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

    using var dbScope = CreateDbScope();
    var db = dbScope.Db;
    db.MenuItems.Should().BeEmpty();
}
```

### 4.5 Coverage requirement — at least one happy path and one failure per slice

For every endpoint slice, generate **at minimum** two tests:

| Test type | What it covers |
|-----------|---------------|
| **Happy path** | Valid request → expected success status code + response body + DB state |
| **Meaningful failure** | Invalid or missing input, non-existent resource, or business-rule violation → expected failure status code + DB not modified |

The failure scenario must be meaningful — it must test a code path that actually
exists in the handler or the domain. Do not invent failure conditions.

Additional tests are encouraged wherever the API has multiple distinct failure
paths (e.g. not-found vs. invalid input vs. conflict), query filtering paths
(such as `GET ...?onlyAvailable=true`), or command side effects (such as cascade
cleanup of referencing entities on deletion).

---

## 5 — Production Database Safety

The test host must **never** touch the production `campus_canteen.db` file.
Guarantee this with the following checks:

1. `CanteenWebApplicationFactory.ConfigureWebHost` removes the production
   `DbContextOptions<CampusCanteenDbContext>` registration before adding the test one.
2. `builder.UseEnvironment("Testing")` suppresses `appsettings.Development.json`
   and prevents the app from applying environment-specific overrides.
3. No test configuration file (e.g. `appsettings.Testing.json`) sets
   `ConnectionStrings:DefaultConnection` to a file path.
4. After running the tests, confirm that `campus_canteen.db` was not modified
   (check last-write timestamp in `dotnet test` CI output).

---

## 6 — Run, Report, and Fix

### 6.1 Run

```
dotnet test dotnet-campus-canteen.Tests/dotnet-campus-canteen.Tests.csproj --verbosity normal
```

Capture the complete console output.

### 6.2 Report in PROMPTS.md

```markdown
### Test run — [YYYY-MM-DD HH:MM]
- Total: X passed, Y failed, Z skipped
- Command: dotnet test ... --verbosity normal

#### Failures
| Test name | Expected | Actual | Root cause |
|-----------|----------|--------|------------|
| Given_X_When_Y_Then_Z | 201 | 400 | Route was /menu-items not /items |
```

### 6.3 Fix failures — the correct way

| Root cause | Correct fix |
|------------|-------------|
| Test asserts wrong status code or body field | Re-read the endpoint; fix the test |
| Test uses wrong route or request shape | Re-read the endpoint; fix the test |
| Skill gave wrong guidance (bad pattern, wrong package) | **Update `SKILL.md`** and regenerate the affected test files |
| Genuine defect in the API | Fix the production code; record in PROMPTS.md; re-run |

> **Never hand-edit generated test code** to make a failing test pass. If the
> skill produced wrong output, improve the skill and regenerate. This is the
> evidence of skill iteration the assignment requires.

---

## 7 — PROMPTS.md Record-Keeping

Maintain `PROMPTS.md` in the repository root. Append a new dated entry for
every session. Use this template:

```markdown
## [YYYY-MM-DD] — <short description, e.g. "Generate integration tests">

### Prompt
<Exact text of the user prompt, or a faithful summary.>

### Skill used
integration-testing (version / date of SKILL.md)

### Inspection findings
<Endpoint inventory table and domain rules from Step 0.>

### Files created or modified
| File | Action | Reason |
|------|--------|--------|
| Program.cs | Appended `public partial class Program {}` | Required for WebApplicationFactory<Program> |
| dotnet-campus-canteen.Tests/... | Created | ... |

### Test results
- Total: X passed, Y failed, Z skipped

#### Failures (if any)
| Test | Expected | Actual | Root cause |
|------|----------|--------|------------|

### Skill changes made (if any)
| Section changed | Before | After | Reason |
|-----------------|--------|-------|--------|

### Outcome
<One or two sentences on whether the skill produced correct tests or needed iteration.>
```

---

## 8 — Example of Expected Output

The snippet below shows what a correctly generated test file looks like.
Generated files must follow this structure exactly.

```csharp
// Features/MenuItems/CreateMenuItemTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Tests.Features.MenuItems;

public class CreateMenuItemTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ValidRequest_When_CreateMenuItem_Then_Returns201AndPersistsItem()
    {
        // Arrange
        var request = new { Name = "Pasta Bolognese", Price = 4.50m, Currency = Currency.EUR };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        body.Should().NotBeNull();
        body!.Name.Should().Be("Pasta Bolognese");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.MenuItems.FindAsync(body.Id);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("Pasta Bolognese");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Given_BlankName_When_CreateMenuItem_Then_Returns400AndDatabaseUnchanged(
        string? name)
    {
        // Arrange
        var request = new { Name = name, Price = 4.50m, Currency = Currency.EUR };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/menuitem", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.MenuItems.Should().BeEmpty();
    }
}
```

---

## 9 — Constraints Summary

1. **Inspect first.** Read every endpoint, entity, and config file. Never guess.
2. **Separate test project.** No test packages in the production `.csproj`.
3. **Real HTTP via `WebApplicationFactory<Program>`.** No direct handler or repository calls.
4. **One open `SqliteConnection` per factory.** Opened in the constructor, closed in `DisposeAsync`. Schema created via `EnsureCreatedAsync` in `InitializeAsync`.
5. **Fresh isolated database per test class.** Each `CanteenWebApplicationFactory` instance uses a new `Guid`-named in-memory database.
6. **Override DB config safely.** Remove `DbContextOptions<CampusCanteenDbContext>` from production registrations before adding the test one.
7. **Never touch the production DB file.** Verify with `UseEnvironment("Testing")` and the absence of file-path connection strings.
8. **Assert triple every time.** HTTP status code + response body + database state.
9. **Failure paths assert DB unchanged.**
10. **At least one happy path and one meaningful failure per slice.**
11. **Given_When_Then names. AAA layout. One behavior per test. No logic in tests.**
12. **FluentAssertions 7.* only.** No xUnit bare asserts.
13. **No hand-edits to generated code.** Fix the skill, then regenerate.
14. **Log everything in PROMPTS.md.** Prompts, inspection findings, file changes, test results, skill iterations.
