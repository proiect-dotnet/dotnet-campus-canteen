---
name: efcore-sqlite-repositories
description: Replaces in-memory repositories with EF Core + SQLite implementations for integration tests and persistent storage in CampusCanteen. Implements Domain repository interfaces (I*Repository) against CampusCanteenDbContext, maps domain entities and value objects via EF Core Fluent API Configurations (value conversions, JSON, enums, value comparers), encapsulates data access with Result / Result<T> error handling without throwing unhandled database exceptions, and registers scoped services in DatabaseExtensions. Use when asked to "replace in-memory repositories with SQLite", "implement IStockRepository with EF Core", "add persistence for integration tests", "create Sqlite<Resource>Repository", or "configure EF Core entity mapping for <Entity>".
---

# EF Core + SQLite Repositories for CampusCanteen

This skill provides persistent SQLite storage for CampusCanteen, replacing in-memory repositories to support integration tests and durable data access. The generated code must look like the repositories and configurations already in `Infrastructure/`. It must use the same namespaces, 2-space indentation, `CampusCanteenDbContext`, file-scoped namespaces, `Result` / `Error` style, error codes (`<Entity>NotFound`, `<Entity>AlreadyExists`, `DatabaseError`), and Fluent API configurations.

Facts about this repo (verified; re-check them if the repo has changed):
- Single project `dotnet-campus-canteen.csproj`, `net10.0`, root namespace `dotnet_campus_canteen`, file-scoped namespaces, nullable enabled.
- `Microsoft.EntityFrameworkCore.Sqlite` (v10.0.14) and `Microsoft.EntityFrameworkCore.Design` (v10.0.14) are already referenced in the project.
- `Domain/Common/Result.cs`, `Domain/Common/ResultT.cs` and `Domain/Common/Error.cs` (`public record Error(string Code, string Message);`) already exist. Use them; do not create another result type.
- Repository interfaces live in `Domain/<Resource>s/I<Resource>Repository.cs`. All are async (`Task<Result>`, `Task<T?>`, `Task<IReadOnlyList<T>>`), including `IStockRepository` (`GetAllStocksAsync`, `SetStockAsync`, `AddStockAsync`, `DeductStocksAsync` returning `Task<Result>`, `GetAllPricesAsync`), which manages `Ingredient` stock quantities and prices.
- Existing SQLite repositories live in `Infrastructure/Sqlite*Repository.cs` (`SqliteMenuItemRepository`, `SqliteDailyMenuRepository`, `SqliteOrderRepository`, `SqliteStudentRepository`, `SqliteStockRepository`).
- `Infrastructure/CampusCanteenDbContext.cs` inherits from `DbContext`, exposes `DbSet<T>` for entities, ignores unmapped types (`modelBuilder.Ignore<OrderLine>()`), and applies configurations automatically via `modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampusCanteenDbContext).Assembly)`.
- Entity configurations live in `Infrastructure/Configurations/<Entity>Configuration.cs` implementing `IEntityTypeConfiguration<TEntity>`.
- DI is registered in `Infrastructure/DatabaseExtensions.cs`. Repositories must be registered as **Scoped** (`services.AddScoped<I<Resource>Repository, Sqlite<Resource>Repository>()`) because `CampusCanteenDbContext` is registered as Scoped.
- Database initialization is performed by `await app.InitializeDatabaseAsync(args)` which calls `await db.Database.EnsureCreatedAsync()` (or recreates and seeds the database). There is no synchronous variant; do not add one.
- Default connection string in `appsettings.json` is `"Data Source=campus_canteen.db"`.
- **Strict Boundary**: No slice or handler under `Features/**` may change. No domain entity or interface under `Domain/**` may change. The repositories and configurations must adapt to the existing domain and feature contracts, not the other way around.

## When to use / when not to use

Use it for:
- Replacing any remaining in-memory repository (such as `InMemoryStockRepository`) with an EF Core + SQLite implementation (`SqliteStockRepository`).
- Implementing an existing `Domain/<Resource>s/I<Resource>Repository.cs` interface with EF Core and SQLite.
- Creating or updating entity configurations in `Infrastructure/Configurations/<Entity>Configuration.cs`.
- Registering new or updated SQLite repositories in `Infrastructure/DatabaseExtensions.cs` and adding corresponding `DbSet<T>` properties in `Infrastructure/CampusCanteenDbContext.cs`.
- Providing persistent storage so that integration tests run against real database state.

Do not use it for:
- Modifying CQRS slices, handlers, commands, queries, or endpoints in `Features/**`. No slice or handler may change.
- Modifying Domain entities, value objects, enums, or repository interface contracts in `Domain/**`.
- Adding mediator libraries, automappers, or changing web/API routing.
- Changing database providers (e.g. switching SQLite to PostgreSQL/SQL Server).

## Rules

### 1. Interface & Domain Fidelity
1. A SQLite repository must implement its corresponding domain interface (`I<Resource>Repository`) faithfully:
   - Match every method name, parameter list, and return type exactly.
   - If the interface returns `Task<Result>`, return `Task<Result>`. If it returns `Task<T?>` or `Task<IReadOnlyList<T>>`, return that exact type.
   - Use only async EF Core calls (`FindAsync`, `ToListAsync`, `ToDictionaryAsync`, `ReloadAsync`, `SaveChangesAsync`). Never call `SaveChanges()`, `Find()` or `.Result` / `.Wait()`.
2. **Never change Domain files**: Do not add public setters, empty constructors, or navigation properties to Domain entities to make EF Core mapping "easier". EF Core's Fluent API must be configured around the existing domain model (using backing fields, private constructors, or value converters).
3. **Never change Feature files**: Endpoints, handlers, requests, and responses depend only on the repository interfaces and must never know whether an implementation is in-memory or SQLite.

### 2. Naming & Folder Structure
4. Repository classes are placed directly in `Infrastructure/` and named `Sqlite<Resource>Repository.cs`:
   - `SqliteMenuItemRepository.cs` for `IMenuItemRepository`
   - `SqliteDailyMenuRepository.cs` for `IDailyMenuRepository`
   - `SqliteOrderRepository.cs` for `IOrderRepository`
   - `SqliteStudentRepository.cs` for `IStudentRepository`
   - `SqliteStockRepository.cs` for `IStockRepository`
5. Configuration classes are placed in `Infrastructure/Configurations/` and named `<Entity>Configuration.cs`:
   - `MenuItemConfiguration.cs`
   - `DailyMenuConfiguration.cs`
   - `OrderConfiguration.cs`
   - `StudentConfiguration.cs`
   - `StockItemConfiguration.cs` (or corresponding entity configuration)
6. Supporting database models/entities that exist purely for persistence (if an aggregate does not have an explicit Domain entity class, such as stock persistence) live in `Infrastructure/` (e.g. `Infrastructure/StockItem.cs`).
7. Namespaces:
   - Repositories and `CampusCanteenDbContext`: `dotnet_campus_canteen.Infrastructure`
   - Configurations: `dotnet_campus_canteen.Infrastructure.Configurations`
   - File-scoped namespaces, 2-space indentation.

### 3. Dependency Injection & Lifetime
8. Constructor injection: Repositories inject `CampusCanteenDbContext context` into `private readonly CampusCanteenDbContext _context;`. Do not use C# 12 primary constructors, to maintain consistency with existing repositories.
9. Lifetime is **Scoped**:
   - `services.AddScoped<I<Resource>Repository, Sqlite<Resource>Repository>();`
   - Never register an EF Core repository as `Singleton`. `CampusCanteenDbContext` is registered with a Scoped lifetime; injecting a scoped `DbContext` into a singleton repository causes lifetime mismatch exceptions (`Cannot consume scoped service ... from singleton ...`).
   - Replace any lingering `services.AddSingleton<I*Repository, InMemory*Repository>()` with `services.AddScoped<I*Repository, Sqlite*Repository>()`.

### 4. Error Handling & Result Pattern
10. All mutating methods returning `Task<Result>` (e.g., `AddAsync`, `UpdateAsync`, `DeleteAsync`) must be wrapped in `try / catch (Exception ex)`.
11. Uncaught exceptions must never escape repository methods returning `Result` or `Result<T>`. On exception, catch `Exception` and return:
    ```csharp
    return Result.Failure(new Error("DatabaseError", ex.Message));
    ```
12. Existence validation on `AddAsync`:
    Before inserting, verify that an entity with the same ID does not already exist:
    ```csharp
    var exists = await _context.<DbSet>.AnyAsync(x => x.Id == item.Id);
    if (exists)
    {
      return Result.Failure(new Error("<Entity>AlreadyExists", $"<Entity> with ID {item.Id} already exists"));
    }
    ```
13. Not found validation on `DeleteAsync`:
    Search for the entity first:
    ```csharp
    var item = await _context.<DbSet>.FindAsync(id);
    if (item is null)
    {
      return Result.Failure(new Error("<Entity>NotFound", $"<Entity> with ID {id} was not found"));
    }
    _context.<DbSet>.Remove(item);
    await _context.SaveChangesAsync();
    return Result.Success();
    ```
14. Detached state validation on `UpdateAsync`:
    Check if the entry is detached and verify existence before updating:
    ```csharp
    var entry = _context.Entry(item);
    if (entry.State == EntityState.Detached)
    {
      var exists = await _context.<DbSet>.AnyAsync(x => x.Id == item.Id);
      if (!exists)
      {
        return Result.Failure(new Error("<Entity>NotFound", $"<Entity> with ID {item.Id} was not found"));
      }
      _context.<DbSet>.Update(item);
    }
    await _context.SaveChangesAsync();
    return Result.Success();
    ```
15. Expected Error Codes:
    - Entity not found: `<Entity>NotFound` (e.g. `MenuItemNotFound`, `DailyMenuNotFound`, `OrderNotFound`, `StudentNotFound`)
    - Entity duplicate: `<Entity>AlreadyExists` (e.g. `MenuItemAlreadyExists`, `DailyMenuAlreadyExists`, `OrderAlreadyExists`, `StudentAlreadyExists`)
    - Unexpected database / persistence error: `DatabaseError`
16. Stock methods (`IStockRepository`):
    - `SetStockAsync` / `AddStockAsync` throw `ArgumentOutOfRangeException` for a negative quantity. `DeductStocksAsync` returns `Result.Failure(new Error("InsufficientStock", ...))` when any ingredient is short and deducts nothing in that case.
    - Writes are serialized with a static `SemaphoreSlim(1, 1)` (`await WaitAsync()` / `Release()` in `finally`), not `lock`, because a `lock` block cannot contain `await`.

### 5. Queries & Read Performance
17. Queries returning lists or projections must use `.AsNoTracking()` to avoid unnecessary change tracking overhead:
    ```csharp
    var items = await _context.<DbSet>.AsNoTracking().ToListAsync();
    return items.AsReadOnly();
    ```
18. Queries returning a single entity by primary key may use `await _context.<DbSet>.FindAsync(id);` or `await _context.<DbSet>.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);`.
19. Filtering methods (e.g. `GetByDateAsync`, `GetByStudentIdAsync`, `GetByLastNameAsync`) must be evaluated in the database query via LINQ (`.Where(...)`, `.FirstOrDefaultAsync(...)`) rather than fetching the whole table into memory.

### 6. Fluent API Entity Configurations
20. Every aggregate entity must have its own configuration class in `Infrastructure/Configurations/` implementing `IEntityTypeConfiguration<TEntity>`.
21. Explicit mapping:
    - Table name: `builder.ToTable("<PluralName>");`
    - Primary key: `builder.HasKey(x => x.Id);`
    - Indexes: Define `builder.HasIndex(...)` on primary keys, lookup keys (e.g. `MenuDate`, `PhoneNumber`, `LastName`), and foreign keys (e.g. `StudentId`).
22. Value conversions & JSON columns:
    - Enums: Store as string using `builder.Property(x => x.Status).HasConversion<string>();` or via JSON serialization with `JsonStringEnumConverter`.
    - Value objects (e.g., `Price`, `PickupWindow`): Serialize to/from JSON in a `TEXT` column with `System.Text.Json.JsonSerializer`.
    - Collections of primitives or value objects (e.g., `IReadOnlyList<Guid>`, `IReadOnlyCollection<Ingredient>`): Map to JSON string in `TEXT` column, bind to private backing field where necessary (`.HasField("_menuItemIds").UsePropertyAccessMode(PropertyAccessMode.Field)`), and **always attach a `ValueComparer<T>`** via `.Metadata.SetValueComparer(...)`. Without a `ValueComparer`, EF Core cannot detect when items are added to or removed from the collection!
23. Unmapped properties:
    - Computed properties or sub-entities configured separately must be explicitly ignored using `builder.Ignore(x => x.PropertyName);` (e.g., `builder.Ignore(o => o.Total);` or `modelBuilder.Ignore<OrderLine>();`).
24. Automatic discovery:
    - `CampusCanteenDbContext.OnModelCreating` runs `modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampusCanteenDbContext).Assembly);`, which automatically registers all `IEntityTypeConfiguration<TEntity>` classes in `Infrastructure/Configurations/`.

## Folder Layout

```
Infrastructure/
  CampusCanteenDbContext.cs                                 ← Registers DbSets, applies configurations
  DatabaseExtensions.cs                           ← Registers DbContext and Scoped repositories
  SqliteMenuItemRepository.cs                     ← Implements IMenuItemRepository
  SqliteDailyMenuRepository.cs                    ← Implements IDailyMenuRepository
  SqliteOrderRepository.cs                        ← Implements IOrderRepository
  SqliteStudentRepository.cs                      ← Implements IStudentRepository
  SqliteStockRepository.cs                        ← Implements IStockRepository (replaces InMemoryStockRepository)
  StockItem.cs                                    ← Persistence model for stock items (if needed)
  Configurations/
    MenuItemConfiguration.cs                      ← IEntityTypeConfiguration<MenuItem>
    DailyMenuConfiguration.cs                     ← IEntityTypeConfiguration<DailyMenu>
    OrderConfiguration.cs                         ← IEntityTypeConfiguration<Order>
    StudentConfiguration.cs                       ← IEntityTypeConfiguration<Student>
    StockItemConfiguration.cs                     ← IEntityTypeConfiguration<StockItem>
```

## Code Examples (Target Shape)

### 1. Fluent API Configuration Example

`Infrastructure/Configurations/MenuItemConfiguration.cs`:
```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
  public void Configure(EntityTypeBuilder<MenuItem> builder)
  {
    builder.ToTable("MenuItems");

    builder.HasKey(m => m.Id);
    builder.HasIndex(m => m.Id);
    builder.HasIndex(m => m.Name);

    var jsonOptions = new JsonSerializerOptions
    {
      PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
      Converters = { new JsonStringEnumConverter() }
    };

    // Value object conversion (Price -> JSON TEXT)
    builder.Property(m => m.Price)
      .HasConversion(
        price => JsonSerializer.Serialize(price, jsonOptions),
        json => JsonSerializer.Deserialize<Price>(json, jsonOptions)!)
      .HasColumnType("TEXT")
      .IsRequired();

    // Collection of enums with ValueComparer
    var ingredientsComparer = new ValueComparer<IReadOnlyCollection<Ingredient>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
      c => c.ToList().AsReadOnly()
    );

    builder.Property(m => m.Ingredients)
      .HasConversion(
        ingredients => JsonSerializer.Serialize(ingredients, jsonOptions),
        json => JsonSerializer.Deserialize<List<Ingredient>>(json, jsonOptions) ?? new List<Ingredient>())
      .HasColumnType("TEXT")
      .Metadata.SetValueComparer(ingredientsComparer);

    builder.Property(m => m.Name)
      .IsRequired()
      .HasMaxLength(200);

    builder.Property(m => m.Description)
      .HasMaxLength(1000);

    builder.Property(m => m.ImgUrl)
      .HasMaxLength(500);
  }
}
```

### 2. SQLite Repository Example (Asynchronous with Result)

`Infrastructure/SqliteMenuItemRepository.cs`:
```csharp
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteMenuItemRepository : IMenuItemRepository
{
  private readonly CampusCanteenDbContext _context;

  public SqliteMenuItemRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result> AddAsync(MenuItem item)
  {
    try
    {
      var exists = await _context.MenuItems.AnyAsync(m => m.Id == item.Id);
      if (exists)
      {
        return Result.Failure(new Error("MenuItemAlreadyExists", $"MenuItem with ID {item.Id} already exists"));
      }

      await _context.MenuItems.AddAsync(item);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<Result> DeleteAsync(Guid id)
  {
    try
    {
      var item = await _context.MenuItems.FindAsync(id);
      if (item is null)
      {
        return Result.Failure(new Error("MenuItemNotFound", $"MenuItem with ID {id} was not found"));
      }

      _context.MenuItems.Remove(item);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<IReadOnlyList<MenuItem>> GetAllAsync()
  {
    var items = await _context.MenuItems.AsNoTracking().ToListAsync();
    return items.AsReadOnly();
  }

  public async Task<MenuItem?> GetByIdAsync(Guid id)
  {
    return await _context.MenuItems.FindAsync(id);
  }

  public async Task<Result> UpdateAsync(MenuItem item)
  {
    try
    {
      var entry = _context.Entry(item);
      if (entry.State == EntityState.Detached)
      {
        var exists = await _context.MenuItems.AnyAsync(m => m.Id == item.Id);
        if (!exists)
        {
          return Result.Failure(new Error("MenuItemNotFound", $"MenuItem with ID {item.Id} was not found"));
        }

        _context.MenuItems.Update(item);
      }

      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }
}
```

### 3. The Stock Repository (`IStockRepository`)

`IStockRepository` in `Domain/Stocks/IStockRepository.cs` is async like the other repositories:
```csharp
public interface IStockRepository
{
  Task<IReadOnlyDictionary<Ingredient, int>> GetAllStocksAsync();
  Task SetStockAsync(Ingredient ingredient, int quantity);
  Task AddStockAsync(Ingredient ingredient, int quantity);
  Task<Result> DeductStocksAsync(IReadOnlyDictionary<Ingredient, int> requiredStocks);
  Task<IReadOnlyDictionary<Ingredient, decimal>> GetAllPricesAsync();
}
```

When implementing `SqliteStockRepository`:
1. Model the persistence entity (`StockItem`) with `Ingredient` as primary key, `Quantity`, and `Price`.
2. Seed the default quantities and prices for all 12 ingredients (Potato, Bread, Ketchup, Mayo, Chicken, Cheese, Lettuce, Tomato, Bun, BeefPatty, Egg, Rice).
3. Use async EF Core calls only (`FindAsync`, `ReloadAsync`, `ToDictionaryAsync`, `SaveChangesAsync`) inside a static `SemaphoreSlim` (rule 16).
4. Keep the domain validation (`ArgumentOutOfRangeException` on a negative quantity for `SetStockAsync` / `AddStockAsync`; `InsufficientStock` failure from `DeductStocksAsync`).
5. Do not add methods that no production handler calls (a single-ingredient read for tests belongs in a test-only extension method).

Example persistence entity:
```csharp
namespace dotnet_campus_canteen.Infrastructure;

public class StockItem
{
  public Ingredient Ingredient { get; set; }
  public int Quantity { get; set; }
  public decimal Price { get; set; }
}
```

Example registration in `Infrastructure/DatabaseExtensions.cs`:
```csharp
services.AddScoped<IStockRepository, SqliteStockRepository>();
```
*(Replaces the previous `services.AddSingleton<IStockRepository, InMemoryStockRepository>();`)*

## Procedure

### A. Replacing an In-Memory Repository with SQLite
1. **Inspect the Domain Interface**:
   Read `Domain/<Resource>s/I<Resource>Repository.cs`. Note every method signature, argument, return type, and expected behavior.
2. **Design the Persistence Model & Configuration**:
   - If the aggregate is a Domain entity, create `Infrastructure/Configurations/<Entity>Configuration.cs` implementing `IEntityTypeConfiguration<T>`.
   - If the domain interface manages data without a direct domain aggregate entity (like `IStockRepository`), create a dedicated persistence class in `Infrastructure/` (e.g. `StockItem.cs`) and configure its table/keys.
   - Configure keys, required properties, max lengths, string enums, and JSON value conversions with `ValueComparer` for any collections.
3. **Register `DbSet<T>` in `CampusCanteenDbContext`**:
   Add `public DbSet<TEntity> <Entities> => Set<TEntity>();` to `Infrastructure/CampusCanteenDbContext.cs` if missing.
4. **Implement `Sqlite<Resource>Repository`**:
   - Create `Infrastructure/Sqlite<Resource>Repository.cs` implementing `I<Resource>Repository`.
   - Inject `CampusCanteenDbContext` via constructor into `private readonly CampusCanteenDbContext _context;`.
   - Implement read queries with `.AsNoTracking()`.
   - Implement mutations (`Add`, `Update`, `Delete`) with `try / catch (Exception ex)` returning `Result.Failure(new Error("DatabaseError", ex.Message))`.
   - Check entity existence before `Add` (`<Entity>AlreadyExists`) and verify entity presence before `Delete` and `Update` (`<Entity>NotFound`).
5. **Update Dependency Injection in `DatabaseExtensions.cs`**:
   - Register the repository as **Scoped**:
     `services.AddScoped<I<Resource>Repository, Sqlite<Resource>Repository>();`
   - Remove or replace any previous in-memory registration.
6. **Seed Initial Data if Required**:
   If the in-memory repository had static or initial seed data required for integration tests, seed it via `modelBuilder.Entity<...>().HasData(...)` in configuration or ensure it is initialized during `InitializeDatabaseAsync()`.
7. **Delete or Deprecate the Old In-Memory Class**:
   Remove the unused `Infrastructure/InMemory*Repository.cs` once the SQLite implementation is in place and verified.
8. **Build and Validate**:
   Run `dotnet build` and execute the checklist.

### Never
- Never modify any file in `Features/**` (no endpoint, handler, command, query, request, or response may change).
- Never modify any interface in `Domain/**/I*Repository.cs`.
- Never register an EF Core repository as `Singleton`.
- Never let unhandled database exceptions escape from repository methods returning `Task<Result>`.
- Never use MediatR or reflection-based repository discovery.
- Never run mutating git commands (`git commit`, `git push`, `git checkout`, `git reset`, `git stash`).

## Checklist (run after generating; fix and re-run until every item passes)

Run from the repo root:

1. **Build passes:**
   `dotnet build` reports `0 Error(s)` and no new warnings.
2. **Features directory is untouched:**
   `git diff --stat -- Features` is completely empty.
3. **Domain interfaces are untouched:**
   `git diff --stat -- Domain` is completely empty.
4. **All repositories are Scoped:**
   In `Infrastructure/DatabaseExtensions.cs`, every repository is registered using `AddScoped<I*Repository, Sqlite*Repository>()`. No SQLite repository is registered as `AddSingleton`.
5. **Repositories implement Domain interfaces:**
   Every `Sqlite*Repository` in `Infrastructure/` implements its corresponding `Domain/**/I*Repository` interface.
6. **Mutations handle exceptions via Result:**
   Every `Task<Result>` method in `Sqlite*Repository.cs` has a `try ... catch (Exception ex)` block returning `Result.Failure(new Error("DatabaseError", ex.Message))`.
7. **Read queries use AsNoTracking:**
   List and query methods in `Sqlite*Repository.cs` use `.AsNoTracking()`.
8. **Configurations implement IEntityTypeConfiguration:**
   All configuration classes in `Infrastructure/Configurations/` implement `IEntityTypeConfiguration<T>` and specify primary keys via `builder.HasKey(...)`.
9. **Collections have ValueComparers:**
   Every JSON-converted collection property in configurations has `.Metadata.SetValueComparer(...)` specified.
10. **Database initialization is maintained:**
    `Program.cs` and `DatabaseExtensions.cs` continue to invoke `await db.Database.EnsureCreatedAsync()` via `await app.InitializeDatabaseAsync(args)`.
