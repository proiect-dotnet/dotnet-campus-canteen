---
name: cqrs
description: Converts or creates CampusCanteen use cases as CQRS commands and queries with hand-written handlers (ICommandHandler / IQueryHandler, resolved through DI, no MediatR), returning Result / Result<T> and mapping Error to 400/404/409 with TypedResults. Use when asked to "convert a slice to CQRS", "refactor <UseCase> into a command/query", "add CQRS handlers", "create a new use case/endpoint for <Resource>", "move logic out of the endpoint into a handler", or any new Create/Update/Delete/Get slice under Features/.
---

# CQRS slices for CampusCanteen

This skill turns one use case into a CQRS slice: a command or query record, a hand-written handler behind a small interface, the existing request/response records, and a thin endpoint. The generated code must look like the code already in `Features/`. It must use the same namespaces, 2-space indentation, `TypedResults`, `ILogger<T>`, log message wording, and `Result` / `Error` style.

Facts about this repo (verified on 2026-10-28). The repo changes, so every time you use this skill, re-verify them first by reading `Infrastructure/DatabaseExtensions.cs`, the files in `Infrastructure/`, `Program.cs` and `Domain/*/I*Repository.cs`. If something below is no longer true, follow the repo and mention the difference in your report:
- Single project `dotnet-campus-canteen.csproj`, `net10.0`, root namespace `dotnet_campus_canteen`, file-scoped namespaces, nullable enabled.
- `Domain/Common/Result.cs`, `Domain/Common/ResultT.cs` and `Domain/Common/Error.cs` (`public record Error(string Code, string Message);`) already exist. Use them; do not create another result type.
- Repository interfaces live in `Domain/<Resource>s/I<Resource>Repository.cs`. `IMenuItemRepository`, `IDailyMenuRepository`, `IStudentRepository` and `IOrderRepository` are fully async (`Task<Result>`, `Task<T?>`, `Task<IReadOnlyList<T>>`). Their implementations are `Infrastructure/SqliteMenuItemRepository.cs`, `SqliteDailyMenuRepository.cs`, `SqliteStudentRepository.cs` and `SqliteOrderRepository.cs` (EF Core, `AppDbContext`). `Domain/Stocks/IStockRepository.cs` is **synchronous** (`int GetStock(Ingredient)`, `bool TryDeductStock(...)`, `void SetStock(...)`, …), and its implementation `Infrastructure/InMemoryStockRepository.cs` exists and is in use (it is not EF Core).
- DI is registered through extension methods: `Infrastructure/DatabaseExtensions.cs` registers the four Sqlite repositories as **Scoped** and `IStockRepository` → `InMemoryStockRepository` as **Singleton**. Handlers are registered as **Scoped** (see `Features/HandlerExtensions.cs`), so a handler can depend on both Scoped and Singleton repositories. Routes are mapped by `Features/<Resource>s/<Resource>Endpoints.cs`, which `Features/EndpointExtensions.cs` calls through `app.MapEndpoints()`.
- Route prefixes (do not change them): `/api/v1/menuitem`, `/api/v1/dailymenus`, `/api/v1/student`, `/api/v1/orders`.

## When to use / when not to use

Use it for:
- Converting an existing slice in `Features/<Resource>/<UseCase>/` to the command/query + handler shape.
- Adding a new use case (a new endpoint) for an existing resource.
- Moving orchestration (load → domain call → persist → map) out of an endpoint into a handler.

Do not use it for:
- Changing domain rules or entities (`Domain/**`). Those belong to the domain, not to this skill.
- Changing persistence, EF configuration or repository interfaces.
- Tests, Swagger setup, or non-HTTP work (for example ML forecasting internals). A forecast endpoint *can* be a query slice, but the model code is outside this skill.

## Rules

Classification
1. A use case that changes state is a **command**: Create*, Update*, Delete*, Add*To*, Remove*From*, and status transitions. A use case that only reads is a **query**: Get*.
2. A query handler never calls `AddAsync`, `UpdateAsync` or `DeleteAsync` on any repository, and never calls a mutating domain method (`Set*`, `Add*`, `Remove*`, `Cancel`, `Mark*`, `Update*`).

Naming (`<UseCase>` = the existing folder name, e.g. `CreateMenuItem`, `UpdateMenuItemPrice`, `GetOrders`)
3. Command record: `<UseCase>Command`. Query record: `<UseCase>Query`. Handler class: `<UseCase>Handler`. Endpoint class: `<UseCase>Endpoint`. HTTP body: `<UseCase>Request`. Result DTO: `<UseCase>Response`.
4. File name = type name + `.cs`, one type per file. Namespace = `dotnet_campus_canteen.Features.<Resource>.<UseCase>`, where `<Resource>` is the plural folder name (`MenuItems`, `DailyMenus`, `Students`, `Orders`).
5. Commands and queries are positional `record`s (`public record CreateMenuItemCommand(...)`) carrying route values plus body values. A value that comes from the query string (for example `bool? onlyAvailable` on GetMenuItems, `Guid? studentId` on GetOrders) is also copied into the command or query record, with the same type and nullability, in the same position as in the old `Handle` signature relative to the other inputs (e.g. `public record GetMenuItemsQuery(bool? OnlyAvailable);`). If a use case has no inputs, it is still a record: `public record GetStudentsQuery();`.

Shared types (created once, see "Shared files")
6. Handlers implement exactly one of:
   - `ICommandHandler<TCommand, TResponse>` → `Task<Result<TResponse>> HandleAsync(TCommand command)` (commands that return data: Create, Update*, Add*To*)
   - `ICommandHandler<TCommand>` → `Task<Result> HandleAsync(TCommand command)` (commands answered with 204: Delete*, Remove*From*)
   - `IQueryHandler<TQuery, TResponse>` → `Task<Result<TResponse>> HandleAsync(TQuery query)`
7. For list queries, `TResponse` is `IReadOnlyList<<UseCase>Response>`. A query that cannot fail still returns `Result.Success(...)`.
8. No mediator library: no MediatR, Mediator, Wolverine, Brighter, or reflection/assembly-scanning registration. Every handler gets one explicit registration line in `Features/HandlerExtensions.cs`.

Handler
9. `public class <UseCase>Handler`, constructor injection into `private readonly` fields (`_repo`, `_logger`; with two repos use `_menuItemRepo`, `_dailyMenuRepo`), as in `Infrastructure/Sqlite*Repository.cs`. Do not use primary constructors.
10. A handler depends only on `Domain` repository interfaces (`I*Repository`) and `ILogger<<UseCase>Handler>`. It never references `AppDbContext`, `Sqlite*Repository`, `InMemory*`, EF Core types, `HttpContext`, or `TypedResults`.
11. Handlers are `async`. They `await` every repository call that returns `Task` and never use `.Result`, `.Wait()` or `async void`. Only methods that return `Task` are awaited: if a repository method is synchronous (for example `IStockRepository.GetStock`), call it directly, without `await` or `Task.Run`, and do not change its interface. A handler may depend on several repositories (rule 9), whatever their lifetime (Scoped Sqlite repositories, Singleton `IStockRepository`). No `CancellationToken` parameter: the repository interfaces do not accept one, and they must not be changed.
12. A handler never `throw`s for expected failures. A missing entity, a domain validation failure, a duplicate or a repository failure is always returned as `Result.Failure...(error)`. Domain errors are passed through unchanged (`Result.Failure<TResponse>(x.Error!)`). Do not rewrite their code or message.
13. A handler may: load entities, return a not-found error when one is `null`, call domain methods, propagate their `Result`, persist through repositories, map entities to the `<UseCase>Response`, log, and coordinate several aggregates when the old endpoint already did so (e.g. the DeleteMenuItem cascade). It may not invent business rules (limits, dates, prices, status rules). Those stay in `Domain/**`. If a rule seems missing, report it; do not add it.
14. Errors a handler creates itself follow the repository wording:
    - not found → `new Error("<Entity>NotFound", $"<Entity> with ID {id} was not found")`
    - duplicate → `new Error("Duplicate<Thing>", "...")`
    - a domain method that returns `bool` (`Student.AddOrder` / `RemoveOrder`): `false` becomes `Error("DuplicateOrder", ...)` or `Error("OrderNotFound", ...)` respectively.
    - validation that the old endpoint did inline, without a domain method (e.g. the currency check in UpdateMenuItem: `if (request.Currency.HasValue && !Enum.IsDefined(request.Currency.Value)) return TypedResults.BadRequest("Invalid currency value.");`) moves into the handler with the same condition and the same message text, and returns `Result.Failure<T>(new Error("Invalid<Thing>", "<same message>"))`, e.g. `new Error("InvalidCurrency", "Invalid currency value.")`. The code must not end in `NotFound`, start with `Duplicate` or end in `AlreadyExists`, so that it maps to 400 like before (rule 16). Its warning log follows rule 15. This is not a new business rule (rule 13): it is the old endpoint's check, moved.
15. Logging moves from the endpoint into the handler. Keep the existing messages and structured placeholders (`"Fetching MenuItem with ID {Id}"`, `"... not found"`, `"Successfully ..."`); use `LogInformation` for start/success and `LogWarning` for each failure. Every failure log line that handles a failed `Result` must include the error text through a structured `{Message}` placeholder filled with `Error.Message`, so the log says *why* the request failed. This includes not-found warnings: create the `Error` first, then log `"<Entity> with ID {Id} not found: {Message}", id, error.Message` and return that same error. If an old message lacks it, keep its wording and append `: {Message}`, e.g. `"Failed to create MenuItem with Name {Name} due to validation error"` → `"Failed to create MenuItem with Name {Name} due to validation error: {Message}", command.Name, menuItemResult.Error!.Message`.

Error → HTTP
16. The HTTP meaning is read from `Error.Code` by `ErrorExtensions.GetKind()`. `Error` itself is not changed.

    | `Error.Code` | `ErrorKind` | HTTP |
    |---|---|---|
    | ends with `NotFound` (`MenuItemNotFound`, `OrderNotFound`, …) | `NotFound` | 404 |
    | ends with `AlreadyExists` or starts with `Duplicate` | `Conflict` | 409 |
    | anything else (`Invalid*`, `InvalidOrderStatusTransition`, `DatabaseError`) | `Validation` | 400 |

    So pick error codes to match the HTTP status you want: a new not-found code must end in `NotFound`, and a new conflict code must start with `Duplicate` or end in `AlreadyExists`.

Endpoint
17. Keep the existing shape: `public class <UseCase>Endpoint` with `public static void Map(RouteGroupBuilder group)` and `private static async Task<...> Handle(...)`. The route template and HTTP verb stay exactly as they are.
18. `Handle` parameters: route values, then the `<UseCase>Request` (if any), then the handler **interface** (`ICommandHandler<...>` / `IQueryHandler<...>`). No repository, no logger, no concrete handler class. A query-string value stays a plain endpoint parameter with the same name, type and nullability as before (e.g. `bool? onlyAvailable`), placed before the handler parameter and in the same order relative to the other inputs as in the old signature. Drop a default value such as `= null` if it would have to come before the required handler parameter (C# requires optional parameters last): optional/nullable query parameters keep working, because minimal APIs treat a nullable query parameter as optional.
19. `Handle` does exactly three things:
    1. Build the command or query by copying route values and request fields. The only expression allowed beyond plain copying is null-coalescing between alternative request shapes (e.g. `request.PickupWindow?.Start ?? request.Start ?? default` in CreateOrder).
    2. `await handler.HandleAsync(...)`.
    3. Map the result.

    No `if` other than `if (result.IsFailure)`, and no domain calls, validation, loops or repository access.
20. Return type: `Results<TSuccess, BadRequest<string>, NotFound<string>, Conflict<string>>`, always in this order, for every endpoint, including queries. On failure it returns `result.Error!.ToHttpResult<TSuccess>()`. On success it returns:
    - Create: `TypedResults.Created($"/api/v1/<prefix>/{result.Value.Id}", result.Value)` (201 + Location, same URL format as today)
    - Get / Update / Add*To*: `TypedResults.Ok(result.Value)` (200)
    - Delete / Remove*From*: `TypedResults.NoContent()` (204)
21. Do not use untyped `IResult`, `Results.Ok(...)` or `Results.Problem(...)`, and do not throw.

Contracts and boundaries
22. `<UseCase>Request` and `<UseCase>Response` keep their names, property names, property order and types, so the JSON contract is unchanged. Do not merge the duplicated Order or Student response records in this skill.
23. Forbidden edits: anything under `Domain/**` (entities, `Result`, `Error`, repository interfaces), anything under `Infrastructure/**`, `*.csproj` (no new packages), route prefixes in `<Resource>Endpoints.cs`. Allowed edits: the slice folder, `Features/Common/*` (only to create the shared files below), `Features/HandlerExtensions.cs`, and the single `AddFeatureHandlers()` line in `Program.cs`.
24. Never run `git commit`, `git push`, `git pull`, `git checkout`, `git reset` or `git stash`. Read-only git (`status`, `diff`, `log`) is fine.

## Folder layout

Command use case (example: CreateMenuItem):
```
Features/MenuItems/CreateMenuItem/
  CreateMenuItemCommand.cs     ← new
  CreateMenuItemHandler.cs     ← new
  CreateMenuItemRequest.cs     ← unchanged
  CreateMenuItemResponse.cs    ← unchanged
  CreateMenuItemEndpoint.cs    ← rewritten (thin)
```

Query use case (example: GetMenuItemById; there is no Request file because the input comes from the route):
```
Features/MenuItems/GetMenuItemById/
  GetMenuItemByIdQuery.cs      ← new
  GetMenuItemByIdHandler.cs    ← new
  GetMenuItemByIdResponse.cs   ← unchanged
  GetMenuItemByIdEndpoint.cs   ← rewritten (thin)
```

Shared, created once:
```
Features/Common/ICommandHandler.cs     ICommandHandler<TCommand>
Features/Common/ICommandHandlerT.cs    ICommandHandler<TCommand, TResponse>   (same "T" suffix convention as Domain/Common/ResultT.cs)
Features/Common/IQueryHandler.cs       IQueryHandler<TQuery, TResponse>
Features/Common/ErrorKind.cs           enum
Features/Common/ErrorExtensions.cs     GetKind() + ToHttpResult<TSuccess>()
Features/HandlerExtensions.cs          AddFeatureHandlers(): one AddScoped line per handler
```

## Shared files (create only if missing; copy exactly)

`Features/Common/ICommandHandler.cs`
```csharp
using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Features.Common;

public interface ICommandHandler<in TCommand>
{
  Task<Result> HandleAsync(TCommand command);
}
```

`Features/Common/ICommandHandlerT.cs`
```csharp
using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Features.Common;

public interface ICommandHandler<in TCommand, TResponse>
{
  Task<Result<TResponse>> HandleAsync(TCommand command);
}
```

`Features/Common/IQueryHandler.cs`
```csharp
using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Features.Common;

public interface IQueryHandler<in TQuery, TResponse>
{
  Task<Result<TResponse>> HandleAsync(TQuery query);
}
```

`Features/Common/ErrorKind.cs`
```csharp
namespace dotnet_campus_canteen.Features.Common;

public enum ErrorKind
{
  Validation,
  NotFound,
  Conflict
}
```

`Features/Common/ErrorExtensions.cs`
```csharp
using dotnet_campus_canteen.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Common;

public static class ErrorExtensions
{
  public static ErrorKind GetKind(this Error error)
  {
    if (error.Code.EndsWith("NotFound", StringComparison.Ordinal))
    {
      return ErrorKind.NotFound;
    }

    if (error.Code.EndsWith("AlreadyExists", StringComparison.Ordinal)
        || error.Code.StartsWith("Duplicate", StringComparison.Ordinal))
    {
      return ErrorKind.Conflict;
    }

    return ErrorKind.Validation;
  }

  public static Results<TSuccess, BadRequest<string>, NotFound<string>, Conflict<string>> ToHttpResult<TSuccess>(this Error error)
    where TSuccess : IResult
  {
    return error.GetKind() switch
    {
      ErrorKind.NotFound => TypedResults.NotFound(error.Message),
      ErrorKind.Conflict => TypedResults.Conflict(error.Message),
      _ => TypedResults.BadRequest(error.Message)
    };
  }
}
```

`Features/HandlerExtensions.cs`: one line per handler, grouped by resource with a `// <Resource>` comment, mirroring `Features/EndpointExtensions.cs`. Lifetime is **Scoped** because the Sqlite repositories (and their `AppDbContext`) are scoped; a Scoped handler can also use the Singleton `IStockRepository`.
```csharp
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

namespace dotnet_campus_canteen.Features;

public static class HandlerExtensions
{
  public static IServiceCollection AddFeatureHandlers(this IServiceCollection services)
  {
    // MenuItems
    services.AddScoped<ICommandHandler<CreateMenuItemCommand, CreateMenuItemResponse>, CreateMenuItemHandler>();
    services.AddScoped<IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse>, GetMenuItemByIdHandler>();

    return services;
  }
}
```
Line shapes by handler kind:
```csharp
services.AddScoped<ICommandHandler<XCommand, XResponse>, XHandler>();                       // command with data
services.AddScoped<ICommandHandler<XCommand>, XHandler>();                                  // command → 204
services.AddScoped<IQueryHandler<XQuery, XResponse>, XHandler>();                           // single-item query
services.AddScoped<IQueryHandler<XQuery, IReadOnlyList<XResponse>>, XHandler>();            // list query
```

`Program.cs`: add exactly one line, directly after the database registration:
```csharp
builder.Services.InitDatabaseConnections(builder.Configuration);
builder.Services.AddFeatureHandlers();
```
(`using dotnet_campus_canteen.Features;` is already present.)

## Example of the target shape (EXAMPLE, not a template to paste blindly)

The code below shows what a converted slice should look like, using the real `MenuItems` resource. It compiles against the current repo when added together with the shared files above.

The example shows the **shape only**. Real slices may have more or different fields than the example (the example includes `Ingredients` because the real `CreateMenuItemRequest` and `GetMenuItemByIdResponse` have it today, but they may change), so always re-read the real slice files before converting them, and take the fields from those files, not from this example.

### Command: CreateMenuItem

`Features/MenuItems/CreateMenuItem/CreateMenuItemCommand.cs`
```csharp
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

public record CreateMenuItemCommand(decimal Price, Currency Currency, string Name, string ImgUrl, string? Description, IReadOnlyCollection<Ingredient>? Ingredients);
```

`Features/MenuItems/CreateMenuItem/CreateMenuItemHandler.cs`
```csharp
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

public class CreateMenuItemHandler : ICommandHandler<CreateMenuItemCommand, CreateMenuItemResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<CreateMenuItemHandler> _logger;

  public CreateMenuItemHandler(IMenuItemRepository repo, ILogger<CreateMenuItemHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<CreateMenuItemResponse>> HandleAsync(CreateMenuItemCommand command)
  {
    _logger.LogInformation("Creating new MenuItem with Name: {ItemName} and Price: {Price} {Currency}", command.Name, command.Price, command.Currency);
    var price = new Price(command.Price, command.Currency);
    var menuItemResult = MenuItem.Create(Guid.NewGuid(), price, command.Name, command.ImgUrl, command.Description, command.Ingredients);
    if (menuItemResult.IsFailure)
    {
      _logger.LogWarning("Failed to create MenuItem with Name {Name} due to validation error: {Message}", command.Name, menuItemResult.Error!.Message);
      return Result.Failure<CreateMenuItemResponse>(menuItemResult.Error!);
    }

    var menuItem = menuItemResult.Value;
    var addResult = await _repo.AddAsync(menuItem);
    if (addResult.IsFailure)
    {
      _logger.LogWarning("Failed to create MenuItem with Name {Name}: {Message}", command.Name, addResult.Error!.Message);
      return Result.Failure<CreateMenuItemResponse>(addResult.Error!);
    }

    _logger.LogInformation("Successfully created MenuItem with ID {Id} and Name {Name}", menuItem.Id, menuItem.Name);
    return Result.Success(new CreateMenuItemResponse(menuItem.Id));
  }
}
```

`Features/MenuItems/CreateMenuItem/CreateMenuItemEndpoint.cs`
```csharp
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

public class CreateMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateMenuItemResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      CreateMenuItemRequest request,
      ICommandHandler<CreateMenuItemCommand, CreateMenuItemResponse> handler
      )
  {
    var command = new CreateMenuItemCommand(request.Price, request.Currency, request.Name, request.ImgUrl, request.Description, request.Ingredients);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateMenuItemResponse>>();
    }

    return TypedResults.Created($"/api/v1/menuitem/{result.Value.Id}", result.Value);
  }
}
```

`CreateMenuItemRequest.cs` and `CreateMenuItemResponse.cs` stay as they are.

### Query: GetMenuItemById

`Features/MenuItems/GetMenuItemById/GetMenuItemByIdQuery.cs`
```csharp
namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public record GetMenuItemByIdQuery(Guid Id);
```

`Features/MenuItems/GetMenuItemById/GetMenuItemByIdHandler.cs`
```csharp
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public class GetMenuItemByIdHandler : IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<GetMenuItemByIdHandler> _logger;

  public GetMenuItemByIdHandler(IMenuItemRepository repo, ILogger<GetMenuItemByIdHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetMenuItemByIdResponse>> HandleAsync(GetMenuItemByIdQuery query)
  {
    _logger.LogInformation("Fetching MenuItem with ID {Id}", query.Id);
    var item = await _repo.GetByIdAsync(query.Id);
    if (item is null)
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {query.Id} was not found");
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", query.Id, error.Message);
      return Result.Failure<GetMenuItemByIdResponse>(error);
    }

    var response = new GetMenuItemByIdResponse(item.Id, item.Price.Value, item.Price.Currency, item.Name, item.ImgUrl, item.Description, item.Ingredients);
    return Result.Success(response);
  }
}
```

`Features/MenuItems/GetMenuItemById/GetMenuItemByIdEndpoint.cs`
```csharp
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public class GetMenuItemByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetMenuItemByIdResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse> handler
      )
  {
    var result = await handler.HandleAsync(new GetMenuItemByIdQuery(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetMenuItemByIdResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
```

### Variant: query with a query-string parameter and a synchronous repository (GetMenuItems)

`GET /api/v1/menuitem/?onlyAvailable=true`. The query-string value goes into the query record (rule 5) and stays a plain `Handle` parameter before the handler (rule 18). `IStockRepository.GetStock` is synchronous, so it is called without `await` (rule 11).

`Features/MenuItems/GetMenuItems/GetMenuItemsQuery.cs`
```csharp
namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public record GetMenuItemsQuery(bool? OnlyAvailable);
```

`HandleAsync` in `GetMenuItemsHandler` (fields `_menuItemRepo`, `_stockRepo`, `_logger`):
```csharp
  public async Task<Result<IReadOnlyList<GetMenuItemsResponse>>> HandleAsync(GetMenuItemsQuery query)
  {
    _logger.LogInformation("Fetching all MenuItems");
    var items = await _menuItemRepo.GetAllAsync();
    if (query.OnlyAvailable == true)
    {
      items = items.Where(item => item.Ingredients.All(i => _stockRepo.GetStock(i) >= 1)).ToList();
    }

    IReadOnlyList<GetMenuItemsResponse> response = items.Select(MapToResponse).ToList();
    return Result.Success(response);
  }
```

Endpoint `Handle`:
```csharp
  private static async Task<Results<Ok<IReadOnlyList<GetMenuItemsResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      bool? onlyAvailable,
      IQueryHandler<GetMenuItemsQuery, IReadOnlyList<GetMenuItemsResponse>> handler
      )
  {
    var result = await handler.HandleAsync(new GetMenuItemsQuery(onlyAvailable));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetMenuItemsResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
```

### Variant: command answered with 204 (Delete)

The handler implements `ICommandHandler<DeleteMenuItemCommand>` and returns `Task<Result>`. It returns `deleteResult` directly on failure and `Result.Success()` at the end. The endpoint ends like this:
```csharp
  private static async Task<Results<NoContent, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      ICommandHandler<DeleteMenuItemCommand> handler
      )
  {
    var result = await handler.HandleAsync(new DeleteMenuItemCommand(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<NoContent>();
    }

    return TypedResults.NoContent();
  }
```

## Procedure

### A. Convert an existing slice
1. **Shared files.** If `Features/Common/ICommandHandler.cs` (and the other shared files) or `Features/HandlerExtensions.cs` are missing, create them from "Shared files", and add the one `AddFeatureHandlers()` line to `Program.cs`. Do this only once per repo.
2. **Read the old slice.** Read every file in `Features/<Resource>/<UseCase>/`. Write down:
   - the HTTP verb and route template from `Map`;
   - every status the old `Handle` returns;
   - the success body;
   - the `Location` URL format (for Create);
   - every log message.
3. **Classify.** Decide command or query (rules 1–2) and pick the interface (rule 6).
4. **Create the command or query record.** One parameter per route value and body field the old handler used, in request order, with route ids first. Copy ALL fields from the REAL current `<UseCase>Request` file (and from the real current entity or `<UseCase>Response` where relevant), not from the example in this skill, and pass every field on to the domain call. If the real request has fields that the example does not have (for example `Ingredients` on CreateMenuItem), include them.
5. **Create the handler.** Move the old `Handle` body into `HandleAsync`, statement for statement:
   - `return TypedResults.NotFound(...)` for a `null` entity → `return Result.Failure<T>(new Error("<Entity>NotFound", ...))`;
   - `return TypedResults.BadRequest(x.Error!.Message)` → `return Result.Failure<T>(x.Error!)`;
   - `return TypedResults.BadRequest("literal text")` from a check written inline in the endpoint → `return Result.Failure<T>(new Error("Invalid<Thing>", "literal text"))` (rule 14, last bullet);
   - the success response construction → `return Result.Success(response)`;
   - logger calls move unchanged, except the `ILogger<>` type argument becomes the handler, and a failure log line without the error text gets `: {Message}` appended (rule 15).
6. **Rewrite the endpoint** to the thin shape (rules 17–21). Keep the `Map` line byte-for-byte.
7. **Keep `<UseCase>Request` / `<UseCase>Response` unchanged.** Delete nothing else. The old endpoint-only code is replaced in place, so no orphan files remain.
8. **Register the handler.** Add its line to `Features/HandlerExtensions.cs` under its resource comment, with the needed `using`. The `<Resource>Endpoints.cs` aggregator does not change, because it still calls `<UseCase>Endpoint.Map(group)`.
9. **Build** with `dotnet build`, then run the checklist.

### B. Create a brand-new use case
1. Do step A.1 if needed.
2. Choose `<UseCase>` (verb + resource + detail, e.g. `GetOrdersByDate`), the verb and the route under the resource's existing prefix. Do not create a new prefix.
3. Create the folder with the files from "Folder layout": Command/Query, Handler, Request (only if there is a body), Response, Endpoint.
4. The handler may only call domain methods and repository methods that **already exist**. If the use case needs a new repository method or domain rule, stop and report exactly what is missing. Do not edit `Domain/**` or `I*Repository`.
5. Add `<UseCase>Endpoint.Map(group);` (plus its `using`) to the resource's `<Resource>Endpoints.cs`, and add the handler line to `Features/HandlerExtensions.cs`.
6. Build and run the checklist.

### Never
- Edit `Domain/**`, `Infrastructure/**` or `*.csproj`, or add packages.
- Change a route, HTTP verb, or Request/Response shape.
- Run `git commit` / `git push` / `git pull` / `git checkout` / `git reset` / `git stash`.

## Checklist (run after generating; fix and re-run until every item passes)

Run from the repo root in Git Bash (the Bash tool in Claude Code), not in PowerShell: the checks use `grep`, `find` and `wc`, and in PowerShell `find` is the Windows `find.exe` and `grep` / `wc` do not exist.

1. **Build passes:** `dotnet build` reports `0 Error(s)` and no new warnings.
2. **No throws in handlers:** `grep -rn "throw" Features --include=*Handler.cs` prints nothing.
3. **Endpoints are thin (converted slices only).** The repo may be only partly converted, and old-style endpoints legitimately use repositories and loggers, so check only the `*Endpoint.cs` files in folders that contain a `*Command.cs` or `*Query.cs`. List them, then run both greps on that list; both must print nothing:
   ```bash
   EPS=$(for d in $(find Features \( -name "*Command.cs" -o -name "*Query.cs" \) -exec dirname {} \; | sort -u); do ls "$d"/*Endpoint.cs; done)
   echo "$EPS"
   grep -lE "Repository|ILogger|\.Create\(|\.Set[A-Z]" $EPS
   grep -nE "foreach|for \(|while|switch" $EPS
   ```
   Also read each of those endpoints: its only `if` is `if (result.IsFailure)`.
4. **Handlers use interfaces only:** `grep -rnE "AppDbContext|Sqlite|InMemory|EntityFrameworkCore|TypedResults|HttpContext" Features --include=*Handler.cs` prints nothing.
5. **Queries do not mutate:** `grep -nE "\.(Add|Update|Delete)Async|\.(Set|Add|Remove|Mark|Cancel|Update)[A-Za-z]*\(" Features/*/Get*/*Handler.cs` prints nothing (query handlers are the ones in `Get*` folders and implement `IQueryHandler`).
6. **One folder per use case:** every `*Command.cs` / `*Query.cs` sits next to exactly one `*Handler.cs` and one `*Endpoint.cs` with the same `<UseCase>` prefix. `find Features -name "*Handler.cs" -not -path "Features/Common/*" | wc -l` equals `grep -c "AddScoped" Features/HandlerExtensions.cs`. (`Features/Common/` is excluded because `ICommandHandler.cs` and `IQueryHandler.cs` also match `*Handler.cs` but are not handlers.)
7. **Every handler is registered:** each `*Handler` class name appears exactly once in `Features/HandlerExtensions.cs`, and `Program.cs` contains `AddFeatureHandlers()` once.
8. **No mediator library:** `grep -rniE "mediatr|wolverine|\bmediator\b" --include=*.cs --include=*.csproj .` prints nothing.
9. **Routes unchanged:** `git diff -- Features | grep -E "^[-+].*\.Map(Get|Post|Put|Patch|Delete)\("` prints nothing for converted slices (new use cases add only `+` lines).
10. **Contracts unchanged:** `git diff --stat -- "Features/**/*Request.cs" "Features/**/*Response.cs"` is empty for converted slices.
11. **Forbidden areas untouched:** `git diff --stat -- Domain Infrastructure "*.csproj"` is empty.
12. **Status codes unchanged:** for each converted slice, compare the statuses noted in Procedure A.2 with the new mapping (rule 16). Every difference must be one of the known differences below. List them in your final report; any other difference is a bug.
13. **All request fields carried over:** for each converted slice, every property of the old `<UseCase>Request` is present in the `<UseCase>Command` (or Query), is copied in the endpoint, and is passed on to the domain call in the handler. Compare against the real Request file, not against the example in this skill.
14. **All query-string parameters carried over:** for each converted slice, every query-string parameter of the old endpoint `Handle` (e.g. `bool? onlyAvailable`, `Guid? studentId`) is present in the `<UseCase>Query` (or Command) and as a parameter of the new `Handle`, with the same name in `Handle` and the same type and nullability. Compare against the old endpoint (`git show HEAD:<path to old Endpoint.cs>`).

### Known, intentional status differences caused by rule 16 (report them, do not "fix" them)
- `POST /api/v1/dailymenus/{id}/menuitems` with an item that is already on the menu (`DuplicateMenuItem`): 400 → **409**.
- `POST /api/v1/student/{id}/orders` with an order that is already linked (`DuplicateOrder`): 400 → **409**.
- Create* when the repository returns `*AlreadyExists`: 400 → **409** (practically unreachable, ids are new Guids).
- Delete* when the repository returns `DatabaseError`: 404 → **400**. Remove*From* when the update fails with `DatabaseError`: 404 → **400**.
- 404 responses that had an empty body now carry the error message as a string body (same status).
