# Code Review Reports

---

## Code Review: 2026-10-28 18:36:36 - Entire Project

- **Scope:** `Entire Project` (`Domain/`, `Features/`, `Infrastructure/`, `Program.cs`)
- **Total Issues Found:** 10 (2 High, 5 Medium, 3 Low)
- **Status:** **All 10 Issues Resolved** (Verified with `dotnet build`)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix | Status |
|---|---|---|---|---|---|---|
| [Issue 1](#issue-1-database-error-mapped-to-404-in-removemenuitem) | `Features/DailyMenus/RemoveMenuItemFromDailyMenu/RemoveMenuItemFromDailyMenuEndpoint.cs:40` | High | Error Handling & Results | Database error mapped to 404 | Return 500/400 on database failure | Resolved |
| [Issue 2](#issue-2-database-error-mapped-to-404-in-removeorder) | `Features/Students/RemoveOrderFromStudent/RemoveOrderFromStudentEndpoint.cs:40` | High | Error Handling & Results | Database error mapped to 404 | Return 500/400 on database failure | Resolved |
| [Issue 3](#issue-3-n-plus-1-queries-in-order-creation-loop) | `Features/Orders/CreateOrder/CreateOrderEndpoint.cs:47` | Medium | Performance & Async | N+1 repository queries in loop | Batch fetch menu items upfront | Resolved |
| [Issue 4](#issue-4-unsynchronized-write-in-inmemorystockrepository) | `Infrastructure/InMemoryStockRepository.cs:65` | Medium | Concurrency & Thread-safety | Unsynchronized dictionary write in SetStock | Lock-free atomic AddOrUpdate & CAS loop | Resolved |
| [Issue 5](#issue-5-duplicate-menu-item-returns-400-instead-of-409) | `Features/DailyMenus/AddMenuItemToDailyMenu/AddMenuItemToDailyMenuEndpoint.cs:42` | Medium | Error Handling & Results | Duplicate item mapped to 400 instead of 409 | Map duplicate errors to Conflict 409 | Resolved |
| [Issue 6](#issue-6-fat-endpoint-orchestration-bypassing-cqrs) | `Features/Orders/CreateOrder/CreateOrderEndpoint.cs:15` | Medium | Architecture & CQRS | Business logic orchestration in endpoint | Extract to CQRS Command & Handler | Resolved |
| [Issue 7](#issue-7-partial-entity-mutation-before-all-validations-pass) | `Features/Students/UpdateStudent/UpdateStudentEndpoint.cs:28` | Medium | Validation & Invariants | Partial mutation before validation completion | Validate all inputs before mutating entity | Resolved |
| [Issue 8](#issue-8-missing-message-placeholder-in-createstudent) | `Features/Students/CreateStudent/CreateStudentEndpoint.cs:24` | Low | Code Style & Logging | Missing structured {Message} in warning log | Include {Message} placeholder with error text | Resolved |
| [Issue 9](#issue-9-missing-message-placeholder-in-deleteorder) | `Features/Orders/DeleteOrder/DeleteOrderEndpoint.cs:23` | Low | Code Style & Logging | Missing structured {Message} in warning log | Include {Message} placeholder with error text | Resolved |
| [Issue 10](#issue-10-empty-notfound-body-in-getdailymenubydate) | `Features/DailyMenus/GetDailyMenuByDate/GetDailyMenuByDateEndpoint.cs:24` | Low | Error Handling & Results | Empty NotFound response body | Return typed NotFound with error message | Resolved |

### Detailed Findings

#### Issue 1: Database error mapped to 404 in RemoveMenuItem
<a id="issue-1-database-error-mapped-to-404-in-removemenuitem"></a>
- **File:Line:** `Features/DailyMenus/RemoveMenuItemFromDailyMenu/RemoveMenuItemFromDailyMenuEndpoint.cs:40`
- **Severity:** High
- **Category:** Error Handling & Results
- **Short Problem:** Database error mapped to 404
- **Short Fix:** Return 500/400 on database failure
- **Status:** **Resolved** (Updated endpoint to return `TypedResults.BadRequest` on database update failure and added `{Message}` to all warning logs).
- **Context & Impact:** When `_dailyMenuRepo.UpdateAsync(dailyMenu)` fails due to a database exception (connection loss, disk error, constraint error), the endpoint returns `TypedResults.NotFound(updateResult.Error!.Message)`. This falsely reports to HTTP clients that the resource does not exist (404), masking internal database persistence failures.
- **Current Code (Fixed):**
  ```csharp
  var updateResult = await repo.UpdateAsync(dailyMenu);
  if (updateResult.IsFailure)
  {
    logger.LogWarning("Failed to update DailyMenu with ID {Id}: {Message}", id, updateResult.Error!.Message);
    return TypedResults.BadRequest(updateResult.Error!.Message);
  }
  ```

#### Issue 2: Database error mapped to 404 in RemoveOrder
<a id="issue-2-database-error-mapped-to-404-in-removeorder"></a>
- **File:Line:** `Features/Students/RemoveOrderFromStudent/RemoveOrderFromStudentEndpoint.cs:40`
- **Severity:** High
- **Category:** Error Handling & Results
- **Short Problem:** Database error mapped to 404
- **Short Fix:** Return 500/400 on database failure
- **Status:** **Resolved** (Updated endpoint return type to include `BadRequest<string>`, returned `TypedResults.BadRequest` on DB update failure, and added `{Message}` placeholders).
- **Context & Impact:** Similar to Issue 1, when persisting changes via `studentRepo.UpdateAsync(student)` fails, the endpoint returns HTTP 404 Not Found rather than a database/server error status, disguising infrastructure write failures as client routing errors.
- **Current Code (Fixed):**
  ```csharp
  var updateRepoResult = await repo.UpdateAsync(student);
  if (updateRepoResult.IsFailure)
  {
    logger.LogWarning("Failed to update Student with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
    return TypedResults.BadRequest(updateRepoResult.Error!.Message);
  }
  ```

#### Issue 3: N+1 queries in order creation loop
<a id="issue-3-n-plus-1-queries-in-order-creation-loop"></a>
- **File:Line:** `Features/Orders/CreateOrder/CreateOrderEndpoint.cs:47`
- **Severity:** Medium
- **Category:** Performance & Async
- **Short Problem:** N+1 repository queries in loop
- **Short Fix:** Batch fetch menu items upfront
- **Status:** **Resolved** (Resolved via CQRS conversion; `CreateOrderHandler` pre-fetches all referenced items in a single query and indexes into a dictionary).
- **Context & Impact:** In `CreateOrderEndpoint.Handle`, the endpoint iterated through `request.Lines` and awaited `menuItemRepo.GetByIdAsync(line.MenuItemId)` individually per line. For orders with numerous lines, this produced N+1 sequential database round trips.
- **Current Code (Fixed):**
  ```csharp
  var requestedMenuItemIds = command.Lines?.Select(l => l.MenuItemId).Distinct().ToList() ?? [];
  var allMenuItems = await _menuItemRepo.GetAllAsync();
  var menuItemsMap = allMenuItems.Where(m => requestedMenuItemIds.Contains(m.Id)).ToDictionary(m => m.Id);
  ```

#### Issue 4: Unsynchronized write in InMemoryStockRepository
<a id="issue-4-unsynchronized-write-in-inmemorystockrepository"></a>
- **File:Line:** `Infrastructure/InMemoryStockRepository.cs:65`
- **Severity:** Medium
- **Category:** Concurrency & Thread-safety
- **Short Problem:** Unsynchronized dictionary write in SetStock
- **Short Fix:** Lock-free atomic AddOrUpdate & CAS loop
- **Status:** **Resolved** (Eliminated `_lock` completely; implemented lock-free thread safety via `_stocks.AddOrUpdate` and a `_stocks.TryUpdate` Compare-And-Swap loop).
- **Context & Impact:** `InMemoryStockRepository` is registered as a Singleton service. `AddStock` and `TryDeductStock` used `lock (_lock)`, but `SetStock` wrote without locking. Replaced all lock primitives with lock-free atomic `ConcurrentDictionary` operations.
- **Current Code (Fixed):**
  ```csharp
  public void SetStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
    _stocks[ingredient] = quantity;
  }

  public void AddStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity to add cannot be negative.");
    _stocks.AddOrUpdate(ingredient, quantity, (_, current) => current + quantity);
  }

  public bool TryDeductStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0) { AddStock(ingredient, -quantity); return true; }
    if (quantity == 0) return true;

    while (true)
    {
      var currentStock = GetStock(ingredient);
      if (currentStock < quantity) return false;
      if (_stocks.TryUpdate(ingredient, currentStock - quantity, currentStock)) return true;
    }
  }
  ```

#### Issue 5: Duplicate menu item returns 400 instead of 409
<a id="issue-5-duplicate-menu-item-returns-400-instead-of-409"></a>
- **File:Line:** `Features/DailyMenus/AddMenuItemToDailyMenu/AddMenuItemToDailyMenuEndpoint.cs:42`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** Duplicate item mapped to 400 instead of 409
- **Short Fix:** Map duplicate errors to Conflict 409
- **Status:** **Resolved** (Endpoint now returns `TypedResults.Conflict` with error message when `addResult.IsFailure`, conforming to REST and CQRS guidelines).
- **Context & Impact:** When an item is already present in a daily menu, `dailyMenu.AddMenuItem` returns `DuplicateMenuItem`. Per the repository's HTTP mapping convention (`ErrorExtensions.ToHttpResult`), duplicate resources map to `409 Conflict`.
- **Current Code (Fixed):**
  ```csharp
  var addResult = dailyMenu.AddMenuItem(request.MenuItemId);
  if (addResult.IsFailure)
  {
    logger.LogWarning("MenuItem {MenuItemId} is already in DailyMenu {DailyMenuId}: {Message}", request.MenuItemId, id, addResult.Error!.Message);
    return TypedResults.Conflict(addResult.Error!.Message);
  }
  ```

#### Issue 6: Fat endpoint orchestration bypassing CQRS
<a id="issue-6-fat-endpoint-orchestration-bypassing-cqrs"></a>
- **File:Line:** `Features/Orders/CreateOrder/CreateOrderEndpoint.cs:15`
- **Severity:** Medium
- **Category:** Architecture & CQRS
- **Short Problem:** Business logic orchestration in endpoint
- **Short Fix:** Extract to CQRS Command & Handler
- **Status:** **Resolved** (Extracted `CreateOrderCommand` and `CreateOrderHandler` implementing `ICommandHandler<CreateOrderCommand, CreateOrderResponse>`, thinned `CreateOrderEndpoint`, and registered scoped in `HandlerExtensions.cs`).
- **Context & Impact:** `CreateOrderEndpoint.Handle` previously injected 3 repositories, validated domain value objects, and saved the order directly. Extracted to a clean CQRS command and handler slice.
- **Current Code (Fixed):**
  ```csharp
  private static async Task<Results<Created<CreateOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      CreateOrderRequest request,
      ICommandHandler<CreateOrderCommand, CreateOrderResponse> handler)
  {
    var command = new CreateOrderCommand(request.StudentId, request.PickupWindow, request.Start, request.End, request.Lines);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateOrderResponse>>();
    }

    return TypedResults.Created($"/api/v1/orders/{result.Value.Id}", result.Value);
  }
  ```

#### Issue 7: Partial entity mutation before all validations pass
<a id="issue-7-partial-entity-mutation-before-all-validations-pass"></a>
- **File:Line:** `Features/Students/UpdateStudent/UpdateStudentEndpoint.cs:28`
- **Severity:** Medium
- **Category:** Validation & Invariants
- **Short Problem:** Partial mutation before validation completion
- **Short Fix:** Validate all inputs before mutating entity
- **Status:** **Resolved** (All 3 field validations execute upfront via `Student.ValidateFirstName`, `Student.ValidateLastName`, and `Student.ValidatePhoneNumber` before any in-memory state is mutated).
- **Context & Impact:** `student.SetFirstName(...)` previously mutated the student instance before `SetLastName(...)` and `SetPhoneNumber(...)` were validated, leaving the tracked entity in a dirty state on validation failure.
- **Current Code (Fixed):**
  ```csharp
  var fnCheck = Student.ValidateFirstName(request.FirstName);
  if (fnCheck.IsFailure) return TypedResults.BadRequest(fnCheck.Error!.Message);

  var lnCheck = Student.ValidateLastName(request.LastName);
  if (lnCheck.IsFailure) return TypedResults.BadRequest(lnCheck.Error!.Message);

  var pnCheck = Student.ValidatePhoneNumber(request.PhoneNumber);
  if (pnCheck.IsFailure) return TypedResults.BadRequest(pnCheck.Error!.Message);

  student.SetFirstName(request.FirstName);
  student.SetLastName(request.LastName);
  student.SetPhoneNumber(request.PhoneNumber);
  ```

#### Issue 8: Missing structured {Message} in CreateStudent
<a id="issue-8-missing-message-placeholder-in-createstudent"></a>
- **File:Line:** `Features/Students/CreateStudent/CreateStudentEndpoint.cs:24`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Missing structured {Message} in warning log
- **Short Fix:** Include {Message} placeholder with error text
- **Status:** **Resolved** (Added `: {Message}` placeholder passing `result.Error!.Message`).
- **Context & Impact:** The warning log omitted the error description, recording only the student name without explaining why creation failed.
- **Current Code (Fixed):**
  ```csharp
  logger.LogWarning("Failed to create Student with Name {FirstName} {LastName} due to validation error: {Message}", request.FirstName, request.LastName, result.Error!.Message);
  ```

#### Issue 9: Missing structured {Message} in DeleteOrder
<a id="issue-9-missing-message-placeholder-in-deleteorder"></a>
- **File:Line:** `Features/Orders/DeleteOrder/DeleteOrderEndpoint.cs:23`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Missing structured {Message} in warning log
- **Short Fix:** Include {Message} placeholder with error text
- **Status:** **Resolved** (Added structured `{Message}` parameter, differentiated between `NotFound` and `BadRequest` on database error).
- **Context & Impact:** The warning log simply stated the order was not found without recording the actual `deleteResult.Error!.Message` payload.
- **Current Code (Fixed):**
  ```csharp
  if (deleteResult.IsFailure)
  {
    if (deleteResult.Error!.Code.EndsWith("NotFound", StringComparison.Ordinal))
    {
      logger.LogWarning("Order with ID {Id} not found: {Message}", id, deleteResult.Error!.Message);
      return TypedResults.NotFound(deleteResult.Error!.Message);
    }

    logger.LogWarning("Failed to delete Order with ID {Id}: {Message}", id, deleteResult.Error!.Message);
    return TypedResults.BadRequest(deleteResult.Error!.Message);
  }
  ```

#### Issue 10: Empty NotFound body in GetDailyMenuByDate
<a id="issue-10-empty-notfound-body-in-getdailymenubydate"></a>
- **File:Line:** `Features/DailyMenus/GetDailyMenuByDate/GetDailyMenuByDateEndpoint.cs:24`
- **Severity:** Low
- **Category:** Error Handling & Results
- **Short Problem:** Empty NotFound response body
- **Short Fix:** Return typed NotFound with error message
- **Status:** **Resolved** (Updated return type to `Results<Ok<GetDailyMenuByDateResponse>, NotFound<string>>` and returned descriptive error body).
- **Context & Impact:** When a daily menu was not found for a date, the endpoint returned an empty HTTP 404 response body, inconsistent with other endpoints.
- **Current Code (Fixed):**
  ```csharp
  if (menu is null)
  {
    var message = $"DailyMenu for date {date} was not found";
    logger.LogWarning("DailyMenu for date {Date} not found: {Message}", date, message);
    return TypedResults.NotFound(message);
  }
  ```

---

## Code Review: 2026-10-28 20:32:00 - Entire Project

- **Scope:** `Entire Project` (`Domain/`, `Features/`, `Infrastructure/`, `Program.cs`)
- **Total Issues Found:** 9 (1 High, 5 Medium, 3 Low)
- **Status:** **All 9 Issues Resolved** (Verified with `dotnet build` and curl integration tests)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix | Status |
|---|---|---|---|---|---|---|
| [Issue 1](#issue-1-database-error-masked-as-404-in-deletestudent) | `Features/Students/DeleteStudent/DeleteStudentEndpoint.cs:23` | High | Error Handling & Results | Database error masked as 404 | Distinguish NotFound from database errors | Resolved |
| [Issue 2](#issue-2-n-plus-1-database-queries-in-getmenuitems) | `Features/MenuItems/GetMenuItems/GetMenuItemsHandler.cs:27` | Medium | Performance & Async | N+1 repository queries in loop | Batch fetch stocks via GetAllStocks | Resolved |
| [Issue 3](#issue-3-unhandled-indexoutofrange-in-order-total) | `Domain/Orders/Order.cs:20` | Medium | Error Handling & Results | Crash in Total if lines empty | Guard index access or default currency | Resolved |
| [Issue 4](#issue-4-business-logic-orchestration-in-updateorder) | `Features/Orders/UpdateOrder/UpdateOrderEndpoint.cs:29` | Medium | Architecture & CQRS | Business logic orchestration in endpoint | Extract slice to CQRS handler | Resolved |
| [Issue 5](#issue-5-unvalidated-order-and-400-for-duplicate) | `Features/Students/AddOrderToStudent/AddOrderToStudentEndpoint.cs:33` | Medium | Validation & Invariants | Unchecked OrderId and 400 for duplicate | Validate order existence and return 409 | Resolved |
| [Issue 6](#issue-6-incomplete-cqrs-adoption-in-students-and-menuitems) | `Features/Students/StudentEndpoints.cs:23` | Medium | Architecture & CQRS | Slices bypass CQRS handler architecture | Convert remaining slices to CQRS handlers | Resolved |
| [Issue 7](#issue-7-untyped-empty-notfound-responses) | `Features/Students/GetStudentById/GetStudentByIdEndpoint.cs:24` | Low | Error Handling & Results | Empty untyped NotFound responses | Return typed NotFound with descriptive error | Resolved |
| [Issue 8](#issue-8-missing-message-placeholder-in-student-patches) | `Features/Students/UpdateStudentFirstName/UpdateStudentFirstNameEndpoint.cs:31` | Low | Code Style & Logging | Missing {Message} in validation warnings | Include {Message} placeholder with error text | Resolved |
| [Issue 9](#issue-9-misleading-placeholder-name-in-addmenuitemtodailymenu) | `Features/DailyMenus/AddMenuItemToDailyMenu/AddMenuItemToDailyMenuEndpoint.cs:36` | Low | Code Style & Logging | Misleading {Id} placeholder in log | Rename {Id} placeholder to {MenuItemId} | Resolved |

### Detailed Findings

#### Issue 1: Database error masked as 404 in DeleteStudent
<a id="issue-1-database-error-masked-as-404-in-deletestudent"></a>
- **File:Line:** `Features/Students/DeleteStudent/DeleteStudentEndpoint.cs:23`
- **Severity:** High
- **Category:** Error Handling & Results
- **Short Problem:** Database error masked as 404
- **Short Fix:** Distinguish NotFound from database errors
- **Status:** **Resolved** (Converted to CQRS with `DeleteStudentHandler` delegating through `ErrorExtensions.ToHttpResult<NoContent>()` returning 404 for missing students and 400 for database failures).
- **Context & Impact:** When `repo.DeleteAsync(id)` fails, the endpoint unconditionally logged `"Student with ID {Id} not found"` and returned `TypedResults.NotFound()`. If `DeleteAsync` failed with a `DatabaseError` (e.g. SQLite connection drop, lock contention, IO error), the persistence failure was falsely reported as a 404 Not Found rather than a database/server error.
- **Current Code (Fixed):**
  ```csharp
  var command = new DeleteStudentCommand(id);
  var result = await handler.HandleAsync(command);
  if (result.IsFailure)
  {
    return result.Error!.ToHttpResult<NoContent>();
  }

  return TypedResults.NoContent();
  ```

#### Issue 2: N+1 database queries in GetMenuItems
<a id="issue-2-n-plus-1-database-queries-in-getmenuitems"></a>
- **File:Line:** `Features/MenuItems/GetMenuItems/GetMenuItemsHandler.cs:27`
- **Severity:** Medium
- **Category:** Performance & Async
- **Short Problem:** N+1 repository queries in loop
- **Short Fix:** Batch fetch stocks via GetAllStocks
- **Status:** **Resolved** (Pre-fetched ingredient stocks upfront using `_stockRepo.GetAllStocks()` and evaluated availability in memory via dictionary lookup).
- **Context & Impact:** When filtering items by availability (`query.OnlyAvailable == true`), the handler evaluated `item.Ingredients.All(i => _stockRepo.GetStock(i) >= 1)`. Because `SqliteStockRepository.GetStock` executes an individual database query per ingredient (`_context.Stocks.Find(ingredient)`), this resulted in N+1 database lookups across the menu catalog.
- **Current Code (Fixed):**
  ```csharp
  var items = await _menuItemRepo.GetAllAsync();
  if (query.OnlyAvailable == true)
  {
    var stocks = _stockRepo.GetAllStocks();
    items = items.Where(item => item.Ingredients.All(i => stocks.TryGetValue(i, out var q) && q >= 1)).ToList();
  }
  ```

#### Issue 3: Unhandled IndexOutOfRangeException in Order.Total
<a id="issue-3-unhandled-indexoutofrange-in-order-total"></a>
- **File:Line:** `Domain/Orders/Order.cs:20`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** Crash in Total if lines empty
- **Short Fix:** Guard index access or default currency
- **Status:** **Resolved** (Added safe count check guarding `_lines[0].UnitPrice.Currency` defaulting to `Currency.USD` if lines collection is empty).
- **Context & Impact:** The `Order.Total` property unconditionally accessed `_lines[0].UnitPrice.Currency`. While domain creation enforces non-empty lines, if an order is deserialized or instantiated in an invalid/empty state in storage or testing, evaluating `Total` threw an unhandled `ArgumentOutOfRangeException`.
- **Current Code (Fixed):**
  ```csharp
  public Price Total => new(
    _lines.Sum(line => line.UnitPrice.Value * line.Quantity),
    _lines.Count > 0 ? _lines[0].UnitPrice.Currency : Currency.USD
  );
  ```

#### Issue 4: Business logic orchestration in UpdateOrder
<a id="issue-4-business-logic-orchestration-in-updateorder"></a>
- **File:Line:** `Features/Orders/UpdateOrder/UpdateOrderEndpoint.cs:29`
- **Severity:** Medium
- **Category:** Architecture & CQRS
- **Short Problem:** Business logic orchestration in endpoint
- **Short Fix:** Extract slice to CQRS handler
- **Status:** **Resolved** (Extracted `UpdateOrderCommand` and `UpdateOrderHandler`, refactored endpoint to thin delegate invoking `ICommandHandler<UpdateOrderCommand, UpdateOrderResponse>`).
- **Context & Impact:** `UpdateOrderEndpoint` directly coordinated repository access, switch-based domain state transitions (`order.Cancel()`, `order.MarkPickedUp()`, `order.MarkNoShow()`), and response mapping inside the HTTP endpoint method.
- **Current Code (Fixed):**
  ```csharp
  var command = new UpdateOrderCommand(id, request.Status);
  var result = await handler.HandleAsync(command);
  if (result.IsFailure)
  {
    return result.Error!.ToHttpResult<Ok<UpdateOrderResponse>>();
  }

  return TypedResults.Ok(result.Value);
  ```

#### Issue 5: Unvalidated OrderId and 400 for duplicate
<a id="issue-5-unvalidated-order-and-400-for-duplicate"></a>
- **File:Line:** `Features/Students/AddOrderToStudent/AddOrderToStudentEndpoint.cs:33`
- **Severity:** Medium
- **Category:** Validation & Invariants
- **Short Problem:** Unchecked OrderId and 400 for duplicate
- **Short Fix:** Validate order existence and return 409
- **Status:** **Resolved** (Injected `IOrderRepository`, validated order existence returning 404 if missing, returned `TypedResults.Conflict` 409 for duplicate order associations, and standardized `{Message}` logging).
- **Context & Impact:** `AddOrderToStudentEndpoint` did not verify that `request.OrderId` existed in `IOrderRepository`, allowing orphaned order GUIDs to be linked to a student. Additionally, when `student.AddOrder(request.OrderId)` failed because the order was already in history, the endpoint returned 400 rather than 409 Conflict.
- **Current Code (Fixed):**
  ```csharp
  var order = await orderRepo.GetByIdAsync(request.OrderId);
  if (order is null)
  {
    var message = $"Order with ID {request.OrderId} not found";
    logger.LogWarning("Order with ID {OrderId} not found: {Message}", request.OrderId, message);
    return TypedResults.NotFound(message);
  }

  var added = student.AddOrder(request.OrderId);
  if (!added)
  {
    var message = $"Order {request.OrderId} is already in Student {id}";
    logger.LogWarning("Order {OrderId} is already in Student {StudentId}: {Message}", request.OrderId, id, message);
    return TypedResults.Conflict(message);
  }
  ```

#### Issue 6: Incomplete CQRS adoption in Students and MenuItems
<a id="issue-6-incomplete-cqrs-adoption-in-students-and-menuitems"></a>
- **File:Line:** `Features/Students/StudentEndpoints.cs:23`
- **Severity:** Medium
- **Category:** Architecture & CQRS
- **Short Problem:** Slices bypass CQRS handler architecture
- **Short Fix:** Convert remaining slices to CQRS handlers
- **Status:** **Resolved** (Converted `UpdateMenuItemName`, `UpdateMenuItemImgUrl`, `UpdateOrder`, and `DeleteStudent` to CQRS Commands and Handlers, registering all 16 handlers in `HandlerExtensions.cs`).
- **Context & Impact:** While MenuItem and DailyMenu CRUD were converted to CQRS handlers, slices like `UpdateMenuItemName`, `UpdateMenuItemImgUrl`, `UpdateOrder`, and `DeleteStudent` remained fat endpoints with embedded orchestration.
- **Current Code (Fixed):**
  ```csharp
  services.AddScoped<ICommandHandler<UpdateMenuItemNameCommand, UpdateMenuItemNameResponse>, UpdateMenuItemNameHandler>();
  services.AddScoped<ICommandHandler<UpdateMenuItemImgUrlCommand, UpdateMenuItemImgUrlResponse>, UpdateMenuItemImgUrlHandler>();
  services.AddScoped<ICommandHandler<UpdateOrderCommand, UpdateOrderResponse>, UpdateOrderHandler>();
  services.AddScoped<ICommandHandler<DeleteStudentCommand>, DeleteStudentHandler>();
  ```

#### Issue 7: Untyped empty NotFound responses
<a id="issue-7-untyped-empty-notfound-responses"></a>
- **File:Line:** `Features/Students/GetStudentById/GetStudentByIdEndpoint.cs:24`
- **Severity:** Low
- **Category:** Error Handling & Results
- **Short Problem:** Empty untyped NotFound responses
- **Short Fix:** Return typed NotFound with descriptive error
- **Status:** **Resolved** (Standardized return types on `NotFound<string>` and returned `TypedResults.NotFound(message)` across `GetStudentByIdEndpoint`, `GetStudentByPhoneNumberEndpoint`, `GetOrderByIdEndpoint`, and student mutation endpoints).
- **Context & Impact:** Multiple endpoints returned untyped `TypedResults.NotFound()` without a message body, inconsistent with the standardized `NotFound<string>` response returned by other endpoints and `ErrorExtensions.ToHttpResult`.
- **Current Code (Fixed):**
  ```csharp
  if (student is null)
  {
    var message = $"Student with ID {id} was not found";
    logger.LogWarning("Student with ID {Id} not found: {Message}", id, message);
    return TypedResults.NotFound(message);
  }
  ```

#### Issue 8: Missing {Message} placeholder in student patches
<a id="issue-8-missing-message-placeholder-in-student-patches"></a>
- **File:Line:** `Features/Students/UpdateStudentFirstName/UpdateStudentFirstNameEndpoint.cs:31`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Missing {Message} in validation warnings
- **Short Fix:** Include {Message} placeholder with error text
- **Status:** **Resolved** (Added structured `{Message}` logging placeholder passing `result.Error!.Message` across `UpdateStudentFirstNameEndpoint`, `UpdateStudentLastNameEndpoint`, `UpdateStudentPhoneNumberEndpoint`, and `UpdateStudentEndpoint`).
- **Context & Impact:** The validation failure log did not output the reason from the domain error, omitting the structured `{Message}` property required across the codebase.
- **Current Code (Fixed):**
  ```csharp
  if (result.IsFailure)
  {
    logger.LogWarning("Failed to update FirstName for Student with ID {Id} due to validation error: {Message}", id, result.Error!.Message);
    return TypedResults.BadRequest(result.Error!.Message);
  }
  ```

#### Issue 9: Misleading placeholder name in AddMenuItemToDailyMenu
<a id="issue-9-misleading-placeholder-name-in-addmenuitemtodailymenu"></a>
- **File:Line:** `Features/DailyMenus/AddMenuItemToDailyMenu/AddMenuItemToDailyMenuEndpoint.cs:36`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Misleading {Id} placeholder in log
- **Short Fix:** Rename {Id} placeholder to {MenuItemId}
- **Status:** **Resolved** (Renamed placeholder `{Id}` to `{MenuItemId}` in warning log template for consistency with telemetry schemas).
- **Context & Impact:** Line 36 logged `logger.LogWarning("MenuItem with ID {Id} not found: {Message}", request.MenuItemId, message);`. The structured placeholder was named `{Id}` rather than `{MenuItemId}`, conflicting with the daily menu `{Id}` placeholder earlier in the method.
- **Current Code (Fixed):**
  ```csharp
  logger.LogWarning("MenuItem with ID {MenuItemId} not found: {Message}", request.MenuItemId, message);
  ```



---

## Code Review: 2026-11-25 18:51:22 - Task 0 v2 API wiring

- **Scope:** `Features/Students/StudentEndpoints.cs`, `Features/Kitchen/KitchenEndpoints.cs`, `Features/EndpointExtensions.cs`
- **Total Issues Found:** 2 (0 High, 1 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-magic-string-gate-for-v2-forecast) | `Features/Kitchen/KitchenEndpoints.cs:83` | Medium | Code Style & Logging | Magic-string gate couples forecast to prefix text | Extract shared prefix constant |
| [Issue 2](#issue-2-duplicated-version-prefix-literals) | `Features/Students/StudentEndpoints.cs:33` | Low | Code Style & Logging | Version prefixes duplicated as inline literals | Centralize route-prefix constants |

### Detailed Findings

#### Issue 1: Magic-String Gate for v2 Forecast
<a id="issue-1-magic-string-gate-for-v2-forecast"></a>
- **File:Line:** `Features/Kitchen/KitchenEndpoints.cs:83`
- **Severity:** Medium
- **Category:** Code Style & Logging
- **Short Problem:** Forecast branch gated on a repeated string literal
- **Short Fix:** Extract the v2 kitchen prefix into a named constant
- **Context & Impact:** The forecast sub-group is wired only when `prefix == "/api/v2/kitchen"`, but that literal also appears in the loop's prefix array. The two literals must stay byte-identical; editing the array entry without updating the guard silently drops `/api/v2/kitchen/forecast/*` with no compile error. A single named constant removes the drift risk.
- **Current Code:**
  ```csharp
  foreach (var prefix in new[] { "/kitchen", "/api/v1/kitchen", "/api/v2/kitchen" })
  {
    // ...
    if (prefix == "/api/v2/kitchen")
    {
      var forecastGroup = root.MapGroup("/forecast");
      GetOrderForecastEndpoint.Map(forecastGroup);
      GetMenuItemForecastEndpoint.Map(forecastGroup);
      GetStockNeedsEndpoint.Map(forecastGroup);
    }
  }
  ```
- **Proposed Fix:**
  ```csharp
  const string V2KitchenPrefix = "/api/v2/kitchen";
  foreach (var prefix in new[] { "/kitchen", "/api/v1/kitchen", V2KitchenPrefix })
  {
    // ...
    if (prefix == V2KitchenPrefix)
    {
      var forecastGroup = root.MapGroup("/forecast");
      GetOrderForecastEndpoint.Map(forecastGroup);
      GetMenuItemForecastEndpoint.Map(forecastGroup);
      GetStockNeedsEndpoint.Map(forecastGroup);
    }
  }
  ```

#### Issue 2: Duplicated Version Prefix Literals
<a id="issue-2-duplicated-version-prefix-literals"></a>
- **File:Line:** `Features/Students/StudentEndpoints.cs:33`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** `/api/v2/...` prefixes repeated as inline literals across feature files
- **Short Fix:** Note the convention; defer centralization to the auth task that formalizes v2
- **Context & Impact:** Both `StudentEndpoints` and `KitchenEndpoints` embed their version prefixes as inline string arrays. This is consistent with the existing v1 pattern, so it is intentional and low-risk for now, but it spreads the `/api/v2` contract across files. A future shared `ApiRoutes` constants holder would keep versions in one place. Deferred because Task 0 must keep v1 byte-for-byte identical and avoid broad refactors (YAGNI).
- **Current Code:**
  ```csharp
  foreach (var prefix in new[] { "/student", "/api/v1/student", "/api/v2/student" })
  ```
- **Proposed Fix:**
  ```csharp
  // Future (out of scope for Task 0): centralize in a shared ApiRoutes class
  // foreach (var prefix in ApiRoutes.StudentPrefixes) { ... }
  ```

---

## Code Review: 2026-11-25 19:23:32 - docker-compose.yaml + HOWTORUN.md (Keycloak local-dev stack)

- **Scope:** `docker-compose.yaml`, `HOWTORUN.md` (Task 1 — local-dev Keycloak + Postgres). No `.cs` code is in scope, so `dotnet build` is not meaningful for these files; the application build is unaffected because no app code, csproj, Dockerfile, or Render config was touched.
- **Total Issues Found:** 4 (0 High, 2 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-postgres-healthcheck-passes-during-first-boot-restart) | `docker-compose.yaml:33` | Medium | Infrastructure & Config | pg_isready may pass during init restart | Scope healthcheck to local socket (`-h`/`-q`) |
| [Issue 2](#issue-2-restart-unless-stopped-on-a-throwaway-dev-stack) | `docker-compose.yaml:22` | Medium | Infrastructure & Config | Dev stack auto-resurrects on reboot | Drop `restart` or use `no` |
| [Issue 3](#issue-3-howtorun-omits-docker-prereq-and-port-conflict) | `HOWTORUN.md:42` | Low | Documentation | No Docker prereq / 8080 conflict note | Add prerequisite + troubleshooting line |
| [Issue 4](#issue-4-bootstrap-admin-password-visible-in-plain-env) | `docker-compose.yaml:59` | Low | Security & Config | Admin creds in plain env (dev-only) | Keep, but comment the prod expectation |

### Detailed Findings

#### Issue 1: Postgres healthcheck passes during first-boot restart
<a id="issue-1-postgres-healthcheck-passes-during-first-boot-restart"></a>
- **File:Line:** `docker-compose.yaml:33`
- **Severity:** Medium
- **Category:** Infrastructure & Config
- **Short Problem:** `pg_isready` may pass during init restart
- **Short Fix:** Scope the check to the local socket and run it quietly
- **Context & Impact:** The official `postgres` image starts a temporary server during first-boot initialization (running init scripts), briefly accepting connections, then restarts. A bare `pg_isready -U keycloak -d keycloak` can report ready against that transient server, so `depends_on: service_healthy` could release Keycloak a moment early on a cold volume. Pinning the probe to the local unix socket (`-h localhost`) and quieting it (`-q`) makes the gate match the server Keycloak will actually use. In this run the `start_period: 30s` masked the race, but the probe should still be precise.
- **Current Code:**
  ```yaml
  test: ["CMD-SHELL", "pg_isready -U keycloak -d keycloak"]
  ```
- **Proposed Fix:**
  ```yaml
  test: ["CMD-SHELL", "pg_isready -h localhost -U keycloak -d keycloak -q"]
  ```

#### Issue 2: `restart: unless-stopped` on a throwaway dev stack
<a id="issue-2-restart-unless-stopped-on-a-throwaway-dev-stack"></a>
- **File:Line:** `docker-compose.yaml:22`
- **Severity:** Medium
- **Category:** Infrastructure & Config
- **Short Problem:** Dev stack auto-resurrects on machine reboot
- **Short Fix:** Remove `restart` (default `no`) for a local-only stack
- **Context & Impact:** `restart: unless-stopped` tells Docker to bring these containers back automatically on daemon/Docker Desktop start. For a stack whose banner declares it is local-dev-only and throwaway, that is surprising: Keycloak and a Postgres server would silently reclaim port 8080 and run in the background after every reboot until explicitly `docker compose down`-ed. Omitting the policy (default `no`) keeps the stack strictly opt-in via `docker compose up`.
- **Current Code:**
  ```yaml
  keycloak-db:
    image: postgres:16
    container_name: keycloak-db
    restart: unless-stopped
  ```
- **Proposed Fix:**
  ```yaml
  keycloak-db:
    image: postgres:16
    container_name: keycloak-db
    # No restart policy: this is a throwaway local stack, start it on demand.
  ```

#### Issue 3: HOWTORUN omits Docker prereq and port conflict
<a id="issue-3-howtorun-omits-docker-prereq-and-port-conflict"></a>
- **File:Line:** `HOWTORUN.md:42`
- **Severity:** Low
- **Category:** Documentation
- **Short Problem:** No Docker prerequisite / 8080 conflict note
- **Short Fix:** Add a one-line prerequisite + troubleshooting note
- **Context & Impact:** The new section assumes a running Docker daemon and a free port 8080. A reader whose Docker Desktop is stopped, or who already runs something on 8080, gets a cryptic failure. A single prerequisite/troubleshooting line removes the most common friction.
- **Current Code:**
  ```markdown
  1. Start Keycloak + its Postgres database:
     ```bash
     docker compose up -d
     ```
  ```
- **Proposed Fix:**
  ```markdown
  > Prerequisite: Docker Desktop (or a Docker daemon) must be running, and port 8080 must be free.

  1. Start Keycloak + its Postgres database:
     ```bash
     docker compose up -d
     ```
  ```

#### Issue 4: Bootstrap admin password visible in plain env (dev-only)
<a id="issue-4-bootstrap-admin-password-visible-in-plain-env"></a>
- **File:Line:** `docker-compose.yaml:59`
- **Severity:** Low
- **Category:** Security & Config
- **Short Problem:** Admin creds in plain env (acceptable for dev)
- **Short Fix:** Keep as-is; the banner already scopes this to local dev
- **Context & Impact:** `KC_BOOTSTRAP_ADMIN_PASSWORD: admin` sits in plain text and is printed in container logs. This is acceptable and intended for a local-dev throwaway stack, and the file banner already says never to reuse these values. No change required beyond the existing warning — recorded for completeness and to document that production must source these from a secret store, not this file.
- **Current Code:**
  ```yaml
  KC_BOOTSTRAP_ADMIN_USERNAME: admin
  KC_BOOTSTRAP_ADMIN_PASSWORD: admin
  ```
- **Proposed Fix:**
  ```yaml
  # Dev-only; production MUST source these from a secret store, never this file.
  KC_BOOTSTRAP_ADMIN_USERNAME: admin
  KC_BOOTSTRAP_ADMIN_PASSWORD: admin
  ```


---

## Code Review: 2026-11-25 19:39:59 - Keycloak realm import (Task 2)

- **Scope:** `keycloak/import/campus-canteen-realm.json`, `docker-compose.yaml`, `HOWTORUN.md`
- **Total Issues Found:** 3 (0 High, 1 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-non-standard-comment-key-in-realm-json) | `keycloak/import/campus-canteen-realm.json:4` | Medium | Infrastructure & Config | Non-standard `comment` key in realm | Move note to JSON-safe field / drop it |
| [Issue 2](#issue-2-redundant-weborigins-wildcard-plus-plus) | `keycloak/import/campus-canteen-realm.json:48` | Low | Security & Config | `webOrigins` mixes `*` wildcard and `+` | Keep `+` plus explicit localhost only |
| [Issue 3](#issue-3-dev-only-plaintext-passwords-in-realm-json) | `keycloak/import/campus-canteen-realm.json:72` | Low | Security & Config | Seed passwords in plaintext (acceptable dev) | Keep; banner scopes to local dev |

### Detailed Findings

#### Issue 1: Non-standard comment key in realm JSON
<a id="issue-1-non-standard-comment-key-in-realm-json"></a>
- **File:Line:** `keycloak/import/campus-canteen-realm.json:4`
- **Severity:** Medium
- **Category:** Infrastructure & Config
- **Short Problem:** Non-standard `comment` key in realm
- **Short Fix:** Drop the key; keep the note in the file header instead
- **Context & Impact:** The Keycloak `RealmRepresentation` has no top-level `comment` property. Keycloak's importer tolerates unknown fields today (JSON ignores unknown properties), but relying on that is fragile across versions and can emit warnings. Keeping the import a strict, valid realm representation avoids surprises. The local-dev warning is still conveyed via the README and compose banner.
- **Current Code:**
  ```json
  "enabled": true,
  "comment": "LOCAL DEVELOPMENT ONLY. Imported on Keycloak startup via --import-realm. ...",
  "sslRequired": "none",
  ```
- **Proposed Fix:**
  ```json
  "enabled": true,
  "sslRequired": "none",
  ```

#### Issue 2: Redundant webOrigins wildcard plus "+"
<a id="issue-2-redundant-weborigins-wildcard-plus-plus"></a>
- **File:Line:** `keycloak/import/campus-canteen-realm.json:48`
- **Severity:** Low
- **Category:** Security & Config
- **Short Problem:** `webOrigins` mixes `*`-wildcard and `+`
- **Short Fix:** Keep `+` (derive from redirect URIs) plus explicit localhost
- **Context & Impact:** `webOrigins` listed `http://localhost:*`, `http://127.0.0.1:*` and `+`. The `+` token already tells Keycloak to allow CORS origins derived from the client's valid redirect URIs, so pairing it with explicit `*`-port wildcards is noisy and mildly over-permissive. For a local-dev Swagger client, keeping `+` alongside the two explicit localhost origins is clearer. Still local-dev only.
- **Current Code:**
  ```json
  "webOrigins": [
    "http://localhost:*",
    "http://127.0.0.1:*",
    "+"
  ],
  ```
- **Proposed Fix:**
  ```json
  "webOrigins": [
    "http://localhost:8080",
    "http://localhost:10000",
    "+"
  ],
  ```

#### Issue 3: Dev-only plaintext passwords in realm JSON
<a id="issue-3-dev-only-plaintext-passwords-in-realm-json"></a>
- **File:Line:** `keycloak/import/campus-canteen-realm.json:72`
- **Severity:** Low
- **Category:** Security & Config
- **Short Problem:** Seed passwords stored in plaintext (acceptable for dev)
- **Short Fix:** Keep as-is; local-dev throwaway identities only
- **Context & Impact:** The seed users carry non-temporary plaintext passwords (`student1` / `kitchen1`). This is intentional and required so the users can log in immediately for local testing; the realm file header, compose banner, and HOWTORUN all scope this to local dev only. No production path consumes this file. Recorded for completeness — production must provision users/secrets out-of-band, never from a committed import.
- **Current Code:**
  ```json
  "credentials": [
    { "type": "password", "value": "student1", "temporary": false }
  ],
  ```
- **Proposed Fix:**
  ```json
  "credentials": [
    { "type": "password", "value": "student1", "temporary": false }
  ]
  ```

---

## Code Review: 2026-11-25 19:46:59 - Task 3: JWT Bearer Authentication Plumbing

- **Scope:** `Program.cs`, `Infrastructure/Authentication/AuthenticationExtensions.cs`, `Infrastructure/Authentication/KeycloakOptions.cs`, `dotnet-campus-canteen.csproj`, `appsettings.json`, `appsettings.Development.json`
- **Total Issues Found:** 2 (0 High, 0 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-middleware-after-mapget) | `Program.cs:42` | Low | Architecture & CQRS | Auth middleware after a mapped route | Acceptable; order is still valid |
| [Issue 2](#issue-2-empty-prod-authority) | `appsettings.json:14` | Low | Validation & Invariants | Empty Authority in base config | Document per-env override requirement |

### Detailed Findings

#### Issue 1: Authentication Middleware Placement After MapGet
<a id="issue-1-middleware-after-mapget"></a>
- **File:Line:** `Program.cs:42`
- **Severity:** Low
- **Category:** Architecture & CQRS
- **Short Problem:** `UseAuthentication`/`UseAuthorization` registered after `app.MapGet("/")`
- **Short Fix:** Leave as-is; middleware order is independent of endpoint mapping order
- **Context & Impact:** In ASP.NET Core minimal APIs, `MapGet`/`MapEndpoints` register endpoints into the routing system; the actual terminal middleware runs last regardless of where `Map*` appears in source. `UseAuthentication()` and `UseAuthorization()` are placed before `MapEndpoints()` and in the correct relative order (authentication before authorization), so `HttpContext.User` is populated before endpoint execution. No behavior change for anonymous callers since nothing calls `RequireAuthorization()`. Verified by the integration-test stack trace showing `AuthenticationMiddleware` → `AuthorizationMiddleware` wrapping endpoint execution.
- **Current Code:**
  ```csharp
  app.MapGet("/", () => Results.Redirect("/swagger"));

  app.UseAuthentication();
  app.UseAuthorization();

  app.MapEndpoints();
  ```
- **Proposed Fix:**
  ```csharp
  // No change required. Order is correct: authentication before authorization,
  // both before endpoint execution. MapGet registration position is irrelevant.
  ```

#### Issue 2: Empty Authority in Base appsettings.json
<a id="issue-2-empty-prod-authority"></a>
- **File:Line:** `appsettings.json:14`
- **Severity:** Low
- **Category:** Validation & Invariants
- **Short Problem:** `Keycloak:Authority` is empty in the base (production) config
- **Short Fix:** Keep empty with `RequireHttpsMetadata: true`; expect per-environment override
- **Context & Impact:** The base config intentionally ships an empty `Authority` and `RequireHttpsMetadata: true`, deferring the real production authority to environment variables / per-env config. Because Task 3 enforces no authorization, an empty authority does not break anonymous requests: the JWT handler only contacts the authority when a bearer token is actually presented and validated. Development config is complete for local Keycloak runs. A future task that enforces auth should supply the production authority via environment config.
- **Current Code:**
  ```json
  "Keycloak": {
    "Authority": "",
    "Audience": "campus-canteen-api",
    "_comment_RequireHttpsMetadata": "Must remain true in production; local development overrides this in appsettings.Development.json.",
    "RequireHttpsMetadata": true
  }
  ```
- **Proposed Fix:**
  ```json
  // No change for Task 3. Provide Keycloak:Authority via production environment
  // configuration (e.g. Keycloak__Authority) before enabling enforcement.
  ```

---

## Code Review: 2026-11-25 20:03:28 - Task 4 (Keycloak role mapping + authorization policies)

- **Scope:** `Infrastructure/Authentication/` (new claims transformation, policy constants, DI wiring) + new unit tests in `dotnet-campus-canteen.UnitTests/Infrastructure/Authentication/`
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

No defects found. The following checks were performed and passed:

- **realm_access JSON parsing** (`KeycloakRolesClaimsTransformation.cs`): the claim arrives as a JSON string; parsing uses `JsonDocument`, clones the root element before disposal, validates `ValueKind` for object/array/string, and swallows `JsonException` so a malformed claim yields no roles rather than breaking authentication.
- **Duplicate-claim guarding**: `identity.HasClaim(ClaimTypes.Role, role)` is checked before every `AddClaim`, so repeated `IClaimsTransformation` invocations (which happen per request) never produce duplicate role claims. Covered by a dedicated guard test.
- **No global enforcement**: `AddAuthorization(ConfigureAuthorizationPolicies)` sets only named policies (`KitchenStaff`, `StudentOnly`, `Authenticated`); no `FallbackPolicy` or `DefaultPolicy` override is set, and no endpoint calls `RequireAuthorization`. Confirmed at runtime: anonymous GETs to `/api/v1/kitchen/menuitem`, `/api/v2/kitchen/menuitem`, and `/api/v1/orders` all returned 200.
- **Policy correctness**: role policies combine `RequireAuthenticatedUser()` with `RequireRole(...)` using the exact Keycloak role strings (`student`, `kitchen-staff`). Cross-checked by tests asserting a kitchen-staff principal satisfies `KitchenStaff` but not `StudentOnly`, and vice versa, and a no-role principal satisfies neither.
- **Lifetime**: `IClaimsTransformation` is registered as a singleton; this is safe because the transformation is stateless (it only reads the incoming principal and mutates that principal's identity), holding no cross-request state.
- **Test quality/conventions**: xUnit + FluentAssertions 7.x, Given_When_Then naming, Arrange-Act-Assert, hand-constructed `ClaimsPrincipal`, no live Keycloak/HTTP. Policies are evaluated against a real `IAuthorizationService` built from a `ServiceCollection` that reuses the production `ConfigureAuthorizationPolicies`, so the tests exercise the exact shipped policy definitions.

---

## Code Review: 2026-02-14 00:00:00 - Task 5 v2 Authorization Enforcement

- **Scope:** `Features/Students/StudentEndpoints.cs`, `Features/Kitchen/KitchenEndpoints.cs`, `dotnet-campus-canteen.IntegrationTests/Infrastructure/*`, `dotnet-campus-canteen.IntegrationTests/Features/Authorization/V2AuthorizationTests.cs`
- **Total Issues Found:** 1 (0 High, 0 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-hardcoded-role-strings-in-test-factory) | `dotnet-campus-canteen.IntegrationTests/Infrastructure/CanteenWebApplicationFactory.cs:80` | Low | Code Style & Logging | Hardcoded role strings vs constants | Use `KeycloakRealmRoles` constants |

### Detailed Findings

#### Issue 1: Hardcoded Role Strings in Test Factory
<a id="issue-1-hardcoded-role-strings-in-test-factory"></a>
- **File:Line:** `dotnet-campus-canteen.IntegrationTests/Infrastructure/CanteenWebApplicationFactory.cs:80`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Role client factories used magic strings `"student"` / `"kitchen-staff"`.
- **Short Fix:** Reference `KeycloakRealmRoles.Student` / `KeycloakRealmRoles.KitchenStaff`.
- **Context & Impact:** The role client helpers duplicated the realm-role string values that already exist as `KeycloakRealmRoles` constants in the production assembly (referenced by the test project). Duplicating them risks drift if a role name ever changes. No functional impact.
- **Current Code:**
  ```csharp
  public HttpClient CreateStudentClient() => CreateClientForRole("student");
  public HttpClient CreateKitchenClient() => CreateClientForRole("kitchen-staff");
  ```
- **Proposed Fix:**
  ```csharp
  public HttpClient CreateStudentClient() => CreateClientForRole(KeycloakRealmRoles.Student);
  public HttpClient CreateKitchenClient() => CreateClientForRole(KeycloakRealmRoles.KitchenStaff);
  ```
- **Status:** FIXED and re-verified (build 0/0, 10/10 enforcement tests pass).

### Review notes (no issues)

- **No policy inside shared `*Endpoint.Map` methods.** `RequireAuthorization` is applied only on the v2 `MapGroup` sub-groups in the two endpoint files, guarded by `isV2`. The shared `Map` methods are untouched, so v1 iterations stay anonymous.
- **No v1 leakage.** Both endpoint files loop `{ "/<legacy>", "/api/v1/<area>", "/api/v2/<area>" }`; only the `isV2` branch calls `RequireAuthorization`. A representative v1 route (`GET /api/v1/student`) returns 200 without a token (asserted by a test).
- **Read-only browse exception.** Kitchen menu/daily sub-groups are split into a write group (`KitchenStaff`) and a sibling browse group (`Authenticated`) under the same path; GET browse routes never collide with POST/PUT/DELETE writes. A student token hitting `GET /api/v2/kitchen/menuitem` returns 200.
- **Test auth handler is Testing-only and does not weaken prod.** `TestAuthHandler` is registered via `ConfigureTestServices` in the test `WebApplicationFactory`, which only runs in the integration-test host. `Program.cs` and `AuthenticationExtensions` are unchanged; production/dev keep the real Keycloak JWT bearer. The authorization policies themselves are left intact, so the real `KitchenStaff`/`StudentOnly`/`Authenticated` policies evaluate against the identity the handler builds.
- **401 vs 403 correctness.** No header / `anonymous` => `AuthenticateResult.NoResult()` (no identity) => 401 on any protected route; a role header builds an authenticated principal so role mismatch yields 403.


---

## Code Review: 2026-11-25 20:44:00 - Task 6 (Swagger OAuth2 + docs)

- **Scope:** `Program.cs` (Swagger OAuth2/OIDC wiring + `UseSwaggerUI`), `README.md`, `HOWTORUN.md`
- **Total Issues Found:** 1 (0 High, 0 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-swagger-client-id-hardcoded) | `Program.cs:17` | Low | Code Style & Logging | Swagger OAuth client id hardcoded as const | Acceptable — documented; audience-derived or dedicated key optional |

### Detailed Findings

#### Issue 1: Swagger Client Id Hardcoded
<a id="issue-1-swagger-client-id-hardcoded"></a>
- **File:Line:** `Program.cs:17`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Swagger OAuth client id is a hardcoded `const`
- **Short Fix:** Acceptable as-is; optionally reuse `KeycloakOptions.Audience`
- **Context & Impact:** The Swagger login client id is declared as `const string swaggerOAuthClientId = "campus-canteen-api"`. The realm's authorization/token URLs ARE config-driven (derived from `KeycloakOptions.Authority`), but the client id is a literal. For this realm the public client id equals the token audience (`KeycloakOptions.Audience`), so it could be sourced from config. It is left as an explicit const on purpose: the Swagger login client is conceptually a separate concern from the token-validation audience (they only coincide here), and hardcoding keeps the intent obvious and avoids coupling the UI login client to the audience validation setting. No runtime or security impact — the client is public (no secret) and the value is correct. Verified against `keycloak/import/campus-canteen-realm.json` (`clientId: campus-canteen-api`).
- **Current Code:**
  ```csharp
  const string swaggerOAuthClientId = "campus-canteen-api";
  ```
- **Proposed Fix:**
  ```csharp
  // Optional, only if UI-login client and token audience should always track together:
  var swaggerOAuthClientId = string.IsNullOrWhiteSpace(keycloakOptions.Audience)
    ? "campus-canteen-api"
    : keycloakOptions.Audience;
  ```

### Review checklist outcome (Task 6 scope)

- **Security definition correctness.** `AddSecurityDefinition("keycloak", ...)` with `Type = OAuth2`, `AuthorizationCode` flow, `AuthorizationUrl`/`TokenUrl` derived from `KeycloakOptions.Authority` (`.../protocol/openid-connect/auth` and `.../token`), plus `openid`/`profile` scopes. Verified the generated `swagger.json` contains these exact URLs under `components.securitySchemes.keycloak`.
- **Security requirement wired.** `AddSecurityRequirement(document => new OpenApiSecurityRequirement { { new OpenApiSecuritySchemeReference("keycloak", document, null), [...] } })`. The `document` host argument is required in Microsoft.OpenApi v2 for the reference to serialize — without it the requirement serialized as `[{}]` (known OpenAPI.NET #2801). Verified final `swagger.json` top-level `security` = `[{"keycloak":["openid","profile"]}]`.
- **PKCE + public client (no secret) in UI.** `UseSwaggerUI` sets `OAuthClientId("campus-canteen-api")`, `OAuthAppName(...)`, `OAuthUsePkce()`, `OAuthScopes("openid","profile")`. No `OAuthClientSecret` is set (public client).
- **No change to endpoint authorization or the auth handler.** `AuthenticationExtensions.cs`, `KeycloakOptions.cs`, `StudentEndpoints.cs`, `KitchenEndpoints.cs` are untouched. Only `Program.cs` Swagger wiring and docs changed. The auth middleware order (`UseAuthentication` → `UseAuthorization`) is unchanged.
- **URLs derived/configured sanely.** URLs come from `KeycloakOptions.Authority` (config-driven). The whole OAuth block is guarded by `if (string.IsNullOrWhiteSpace(keycloakOptions.Authority)) return;`, so environments with no Keycloak authority (e.g. prod `appsettings.json` default empty Authority) emit no OAuth scheme and the doc is unchanged there — matching the existing JWT setup that also keys off the same section.
- **Docs accuracy.** README "Authentication" table and HOWTORUN sections match the actual policies read from `StudentEndpoints.cs`/`KitchenEndpoints.cs` (v2 student→`student`, v2 student browse→authenticated, v2 kitchen writes/orders/stocks/forecast→`kitchen-staff`, v2 kitchen browse→authenticated, v1 anonymous). The re-import gotcha (`down -v`), the two token-fetch methods, the frontend bearer-header note, and the local redirect-URI note are all present.
- **Redirect-URI port caveat.** The realm client allows wildcard `http://localhost:*`, so `http://localhost:5119/swagger/oauth2-redirect.html` (dev port) is covered without any realm edit. Documented in HOWTORUN. The realm JSON was NOT edited (out of scope).
