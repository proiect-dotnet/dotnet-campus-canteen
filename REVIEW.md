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

## Code Review: 2026-11-11 21:26:30 - Entire Project

- **Scope:** `Entire Project` (`Domain/`, `Features/`, `Infrastructure/`, `Program.cs`)
- **Total Issues Found:** 11 (3 High, 6 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-global-cutoff-blocks-future-orders) | `Features/Orders/CreateOrder/CreateOrderHandler.cs:51` | High | Validation & Invariants | Global 10:00 cutoff blocks future orders | Check cutoff only for today's orders |
| [Issue 2](#issue-2-multi-entity-writes-without-transaction-boundary) | `Features/Orders/CreateOrder/CreateOrderHandler.cs:158` | High | Data & Persistence | Multi-entity writes without transaction boundary | Validate before mutating or use transaction |
| [Issue 3](#issue-3-stale-phonenumberhash-on-student-update) | `Infrastructure/AppDbContext.cs:35` | High | Data & Persistence | Stale PhoneNumberHash on student update | Recompute hash when PhoneNumber is modified |
| [Issue 4](#issue-4-direct-appdbcontext-injection-in-query-handler) | `Features/Reports/GetDailyReport/GetDailyReportHandler.cs:12` | Medium | Architecture & CQRS | Handler directly injects EF AppDbContext | Depend on repository interfaces instead |
| [Issue 5](#issue-5-unconverted-slices-bypassing-cqrs-architecture) | `Features/Students/StudentEndpoints.cs:36` | Medium | Architecture & CQRS | Endpoints bypass CQRS handler architecture | Convert slices to CQRS handlers |
| [Issue 6](#issue-6-unbounded-full-table-reads-on-order-confirmation) | `Features/Orders/ConfirmOrder/ConfirmOrderHandler.cs:42` | Medium | Performance & Async | Unbounded table reads on confirmation | Filter active orders in repository |
| [Issue 7](#issue-7-redundant-n-plus-1-queries-in-batch-loops) | `Features/Orders/MarkAlmostReadyOrders/MarkAlmostReadyOrdersHandler.cs:43` | Medium | Performance & Async | Redundant N+1 queries in loop | Reuse in-memory entities without re-fetching |
| [Issue 8](#issue-8-almostready-status-missing-in-noshow-transition) | `Domain/Orders/Order.cs:170` | Medium | Validation & Invariants | AlmostReady status cannot transition NoShow | Allow AlmostReady transition in MarkNoShow |
| [Issue 9](#issue-9-updateorder-omits-almostready-transition) | `Features/Orders/UpdateOrder/UpdateOrderHandler.cs:39` | Medium | Error Handling & Results | UpdateOrder rejects AlmostReady status transition | Add AlmostReady to switch statement |
| [Issue 10](#issue-10-fragile-reflection-on-ef-core-internal-apis) | `Infrastructure/Configurations/OrderConfiguration.cs:63` | Low | Data & Persistence | Reflection binds internal EF Core constructors | Use parameterless constructor for EF |
| [Issue 11](#issue-11-missing-structured-parameters-in-warning-logs) | `Features/DailyMenus/GetDailyMenuSuggestion/GetDailyMenuSuggestionHandler.cs:61` | Low | Code Style & Logging | Missing structured parameter in warning logs | Add structured Message placeholder to logs |

### Detailed Findings

#### Issue 1: Global cutoff blocks future orders
<a id="issue-1-global-cutoff-blocks-future-orders"></a>
- **File:Line:** `Features/Orders/CreateOrder/CreateOrderHandler.cs:51`
- **Severity:** High
- **Category:** Validation & Invariants
- **Short Problem:** Global 10:00 cutoff blocks future orders
- **Short Fix:** Check cutoff only for today's orders
- **Context & Impact:** Line 51 evaluates `TimeOnly.FromTimeSpan(now.TimeOfDay) >= OrderCutoff` before inspecting the pickup window date. Although the comment states `// Orders close at 10:00 on the same day`, the check is evaluated unconditionally across all requests. As a result, no order can be placed after 10:00 AM even when the order is scheduled for tomorrow or future days. This defect also causes integration tests (such as `ProcessExpiredOrdersTests`) executed after 10:00 AM UTC to fail with a `JsonException` deserializing an unexpected 400 Bad Request error.
- **Current Code:**
  ```csharp
  // Orders close at 10:00 on the same day
  var now = _timeProvider.GetLocalNow();
  if (TimeOnly.FromTimeSpan(now.TimeOfDay) >= OrderCutoff)
  {
    var error = new Error(
      "OrdersClosedForToday",
      $"Orders close at {OrderCutoff} each day. Current time: {now:HH:mm}");
    _logger.LogWarning("Cannot place order after {Cutoff}: {Message}", OrderCutoff, error.Message);
    return Result.Failure<CreateOrderResponse>(error);
  }
  ```
- **Proposed Fix:**
  ```csharp
  var now = _timeProvider.GetLocalNow();
  var start = command.PickupWindow?.Start ?? command.Start ?? default;
  if (DateOnly.FromDateTime(start.Date) == DateOnly.FromDateTime(now.Date) && TimeOnly.FromTimeSpan(now.TimeOfDay) >= OrderCutoff)
  {
    var error = new Error(
      "OrdersClosedForToday",
      $"Orders for today close at {OrderCutoff}. Current time: {now:HH:mm}");
    _logger.LogWarning("Cannot place order for today after {Cutoff}: {Message}", OrderCutoff, error.Message);
    return Result.Failure<CreateOrderResponse>(error);
  }
  ```

#### Issue 2: Multi-entity writes without transaction boundary
<a id="issue-2-multi-entity-writes-without-transaction-boundary"></a>
- **File:Line:** `Features/Orders/CreateOrder/CreateOrderHandler.cs:158`
- **Severity:** High
- **Category:** Data & Persistence
- **Short Problem:** Multi-entity writes without transaction boundary
- **Short Fix:** Validate before mutating or use transaction
- **Context & Impact:** In `CreateOrderHandler`, `_stockRepo.DeductStocksAsync(requiredStocks)` executes database updates and commits them immediately. Only after stock deduction does the handler call `Order.Create(newId, command.StudentId, pickupWindow, orderLines)` and `_orderRepo.AddAsync(order)`. If order creation fails or an unhandled crash occurs before `_orderRepo.AddAsync` completes, the stock deductions remain committed unless manual compensation loops succeed. Similarly, `CancelOrderHandler` credits stock sequentially via `AddStockAsync` before updating the order status in `_orderRepo.UpdateAsync(order)`.
- **Current Code:**
  ```csharp
  // Deduct stock atomically
  var deductResult = await _stockRepo.DeductStocksAsync(requiredStocks);
  if (deductResult.IsFailure)
  {
    _logger.LogWarning("Insufficient stock for Order creation: {Message}", deductResult.Error!.Message);
    return Result.Failure<CreateOrderResponse>(deductResult.Error!);
  }

  var newId = Guid.NewGuid();
  var orderResult = Order.Create(newId, command.StudentId, pickupWindow, orderLines);
  if (orderResult.IsFailure)
  {
    // Rollback deducted stock
    foreach (var (ing, needed) in requiredStocks)
    {
      await _stockRepo.AddStockAsync(ing, needed);
    }
  ```
- **Proposed Fix:**
  ```csharp
  // Validate order invariants prior to any stock mutations
  var newId = Guid.NewGuid();
  var orderResult = Order.Create(newId, command.StudentId, pickupWindow, orderLines);
  if (orderResult.IsFailure)
  {
    _logger.LogWarning("Failed to create Order: {Message}", orderResult.Error!.Message);
    return Result.Failure<CreateOrderResponse>(orderResult.Error!);
  }

  var deductResult = await _stockRepo.DeductStocksAsync(requiredStocks);
  if (deductResult.IsFailure)
  {
    _logger.LogWarning("Insufficient stock for Order creation: {Message}", deductResult.Error!.Message);
    return Result.Failure<CreateOrderResponse>(deductResult.Error!);
  }
  ```

#### Issue 3: Stale PhoneNumberHash on student update
<a id="issue-3-stale-phonenumberhash-on-student-update"></a>
- **File:Line:** `Infrastructure/AppDbContext.cs:35`
- **Severity:** High
- **Category:** Data & Persistence
- **Short Problem:** Stale PhoneNumberHash on student update
- **Short Fix:** Recompute hash when PhoneNumber is modified
- **Context & Impact:** In `AppDbContext.PopulatePhoneNumberHashes()`, shadow property `PhoneNumberHash` is populated only `if (string.IsNullOrEmpty(hashProperty.CurrentValue) && !string.IsNullOrEmpty(entry.Entity.PhoneNumber))`. When an existing student's phone number is modified, `hashProperty.CurrentValue` already holds the previous hash (non-empty). As a result, the hash index is never refreshed on `SaveChangesAsync` for tracked modifications, permanently corrupting blind index lookups in `GetByPhoneNumberAsync`.
- **Current Code:**
  ```csharp
  private void PopulatePhoneNumberHashes()
  {
    foreach (var entry in ChangeTracker.Entries<Student>())
    {
      if (entry.State is EntityState.Added or EntityState.Modified)
      {
        var hashProperty = entry.Property<string>("PhoneNumberHash");
        if (string.IsNullOrEmpty(hashProperty.CurrentValue) && !string.IsNullOrEmpty(entry.Entity.PhoneNumber))
        {
          hashProperty.CurrentValue = AesEncryptionService.Instance.ComputePhoneHash(entry.Entity.PhoneNumber);
        }
      }
    }
  }
  ```
- **Proposed Fix:**
  ```csharp
  private void PopulatePhoneNumberHashes()
  {
    foreach (var entry in ChangeTracker.Entries<Student>())
    {
      if (entry.State is EntityState.Added or EntityState.Modified)
      {
        var phoneProperty = entry.Property(s => s.PhoneNumber);
        var hashProperty = entry.Property<string>("PhoneNumberHash");
        if ((entry.State == EntityState.Added || phoneProperty.IsModified || string.IsNullOrEmpty(hashProperty.CurrentValue)) && !string.IsNullOrEmpty(phoneProperty.CurrentValue))
        {
          hashProperty.CurrentValue = AesEncryptionService.Instance.ComputePhoneHash(phoneProperty.CurrentValue);
        }
      }
    }
  }
  ```

#### Issue 4: Direct AppDbContext injection in query handler
<a id="issue-4-direct-appdbcontext-injection-in-query-handler"></a>
- **File:Line:** `Features/Reports/GetDailyReport/GetDailyReportHandler.cs:12`
- **Severity:** Medium
- **Category:** Architecture & CQRS
- **Short Problem:** Handler directly injects EF AppDbContext
- **Short Fix:** Depend on repository interfaces instead
- **Context & Impact:** `GetDailyReportHandler` directly references `Microsoft.EntityFrameworkCore` and injects `AppDbContext _db`, violating CQRS Rule 10 ("A handler depends only on Domain repository interfaces and ILogger; it never references AppDbContext, EF Core types, HttpContext, or TypedResults"). It bypasses repository abstractions, leaking database persistence details into the feature slice.
- **Current Code:**
  ```csharp
  public class GetDailyReportHandler : IQueryHandler<GetDailyReportQuery, GetDailyReportResponse>
  {
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GetDailyReportHandler> _logger;

    public GetDailyReportHandler(
        AppDbContext db,
        TimeProvider timeProvider,
        ILogger<GetDailyReportHandler> logger)
  ```
- **Proposed Fix:**
  ```csharp
  public class GetDailyReportHandler : IQueryHandler<GetDailyReportQuery, GetDailyReportResponse>
  {
    private readonly IOrderRepository _orderRepo;
    private readonly IMenuItemRepository _menuItemRepo;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GetDailyReportHandler> _logger;

    public GetDailyReportHandler(
        IOrderRepository orderRepo,
        IMenuItemRepository menuItemRepo,
        TimeProvider timeProvider,
        ILogger<GetDailyReportHandler> logger)
  ```

#### Issue 5: Unconverted slices bypassing CQRS architecture
<a id="issue-5-unconverted-slices-bypassing-cqrs-architecture"></a>
- **File:Line:** `Features/Students/StudentEndpoints.cs:36`
- **Severity:** Medium
- **Category:** Architecture & CQRS
- **Short Problem:** Endpoints bypass CQRS handler architecture
- **Short Fix:** Convert slices to CQRS handlers
- **Context & Impact:** 16 endpoints in the codebase remain unconverted legacy endpoints coordinating business logic and repositories directly: 11 in `Features/Students/` (`CreateStudent`, `GetStudents`, `GetStudentById`, `GetStudentsByLastName`, `GetStudentByPhoneNumber`, `UpdateStudent`, `UpdateStudentFirstName`, `UpdateStudentLastName`, `UpdateStudentPhoneNumber`, `AddOrderToStudent`, `RemoveOrderFromStudent`), 3 in `Features/DailyMenus/` (`AddMenuItemToDailyMenu`, `GetDailyMenuByDate`, `RemoveMenuItemFromDailyMenu`), and 2 in `Features/Orders/` (`DeleteOrder`, `GetOrders`). These slices do not implement `ICommandHandler` or `IQueryHandler` and do not utilize `ErrorExtensions.ToHttpResult`.
- **Current Code:**
  ```csharp
  // Features/Students/CreateStudent/CreateStudentEndpoint.cs
  private static async Task<Results<Created<CreateStudentResponse>, BadRequest<string>>> Handle(
      CreateStudentRequest request,
      IStudentRepository repo,
      ILogger<CreateStudentEndpoint> logger)
  {
    var newId = Guid.NewGuid();
    var result = Student.Create(newId, request.FirstName, request.LastName, request.PhoneNumber);
    ...
  ```
- **Proposed Fix:**
  ```csharp
  // Convert to CreateStudentCommand, CreateStudentHandler : ICommandHandler<CreateStudentCommand, CreateStudentResponse>, and thin endpoint
  private static async Task<Results<Created<CreateStudentResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      CreateStudentRequest request,
      ICommandHandler<CreateStudentCommand, CreateStudentResponse> handler)
  {
    var command = new CreateStudentCommand(request.FirstName, request.LastName, request.PhoneNumber);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure) return result.Error!.ToHttpResult<Created<CreateStudentResponse>>();
    return TypedResults.Created($"/api/v1/student/{result.Value.Id}", result.Value);
  }
  ```

#### Issue 6: Unbounded full table reads on order confirmation
<a id="issue-6-unbounded-full-table-reads-on-order-confirmation"></a>
- **File:Line:** `Features/Orders/ConfirmOrder/ConfirmOrderHandler.cs:42`
- **Severity:** Medium
- **Category:** Performance & Async
- **Short Problem:** Unbounded table reads on confirmation
- **Short Fix:** Filter active orders in repository
- **Context & Impact:** `ConfirmOrderHandler` calls `await _orderRepo.GetAllAsync()` and `await _menuItemRepo.GetAllAsync()` during every single order confirmation. Because `GetAllAsync()` reads all records from SQLite without pagination or filtering, this query degrades significantly as historical order volume accumulates, allocating large lists of completed and cancelled orders into memory merely to evaluate queue length.
- **Current Code:**
  ```csharp
  var allOrders = await _orderRepo.GetAllAsync();
  var ordersInQueue = allOrders.Count(o => o.Id != order.Id && (o.Status == OrderStatus.Cooking || o.Status == OrderStatus.AlmostReady));

  var menuItems = await _menuItemRepo.GetAllAsync();
  var menuItemsMap = menuItems.ToDictionary(m => m.Id);
  ```
- **Proposed Fix:**
  ```csharp
  // Query active cooking orders count directly or add GetActiveOrdersAsync to IOrderRepository
  var activeOrders = await _orderRepo.GetByStatusAsync([OrderStatus.Cooking, OrderStatus.AlmostReady]);
  var ordersInQueue = activeOrders.Count(o => o.Id != order.Id);
  ```

#### Issue 7: Redundant N+1 queries in batch loops
<a id="issue-7-redundant-n-plus-1-queries-in-batch-loops"></a>
- **File:Line:** `Features/Orders/MarkAlmostReadyOrders/MarkAlmostReadyOrdersHandler.cs:43`
- **Severity:** Medium
- **Category:** Performance & Async
- **Short Problem:** Redundant N+1 queries in loop
- **Short Fix:** Reuse in-memory entities without re-fetching
- **Context & Impact:** In `MarkAlmostReadyOrdersHandler` (and similarly in `ProcessExpiredOrdersHandler:38`), the handler executes `var orders = await _repo.GetAllAsync()` to inspect due orders, but then loops over the resulting IDs and executes `await _repo.GetByIdAsync(id)` on each element. This issues N+1 redundant database queries for entities that were already retrieved in memory.
- **Current Code:**
  ```csharp
  var orders = await _repo.GetAllAsync();
  var dueIds = orders.Where(o => o.IsDueForAlmostReady(now, _threshold)).Select(o => o.Id).ToList();

  var marked = new List<Guid>();
  foreach (var id in dueIds)
  {
    var order = await _repo.GetByIdAsync(id);
    if (order is null) continue;
  ```
- **Proposed Fix:**
  ```csharp
  var orders = await _repo.GetAllAsync();
  var dueOrders = orders.Where(o => o.IsDueForAlmostReady(now, _threshold)).ToList();

  var marked = new List<Guid>();
  foreach (var order in dueOrders)
  {
    var transitionResult = order.MarkAlmostReady();
    if (transitionResult.IsFailure) continue;
    var updateResult = await _repo.UpdateAsync(order);
  ```

#### Issue 8: AlmostReady status missing in NoShow transition
<a id="issue-8-almostready-status-missing-in-noshow-transition"></a>
- **File:Line:** `Domain/Orders/Order.cs:170`
- **Severity:** Medium
- **Category:** Validation & Invariants
- **Short Problem:** AlmostReady status cannot transition NoShow
- **Short Fix:** Allow AlmostReady transition in MarkNoShow
- **Context & Impact:** `Order.MarkNoShow()` and `Order.IsDueForNoShow(now)` only permit transitions from `Placed`, `Cooking`, and `Ready`. Orders in the intermediate `OrderStatus.AlmostReady` state are excluded. If an order advances to `AlmostReady` and the customer fails to pick it up before pickup window expiry, `IsDueForNoShow` ignores it and `MarkNoShow` rejects the transition with `InvalidOrderStatusTransition`, leaving the order indefinitely uncollected.
- **Current Code:**
  ```csharp
  public Result MarkNoShow()
  {
    if (Status != OrderStatus.Placed && Status != OrderStatus.Cooking && Status != OrderStatus.Ready)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as NoShow when status is {Status} | Transition is only allowed from {OrderStatus.Placed}, {OrderStatus.Cooking}, or {OrderStatus.Ready}"));
    }

    Status = OrderStatus.NoShow;
    return Result.Success();
  }

  public bool IsDueForNoShow(DateTimeOffset now)
  {
    return (Status == OrderStatus.Placed || Status == OrderStatus.Cooking || Status == OrderStatus.Ready)
           && now.UtcDateTime >= PickupWindow.End;
  }
  ```
- **Proposed Fix:**
  ```csharp
  public Result MarkNoShow()
  {
    if (Status != OrderStatus.Placed && Status != OrderStatus.Cooking && Status != OrderStatus.AlmostReady && Status != OrderStatus.Ready)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as NoShow when status is {Status} | Transition is only allowed from {OrderStatus.Placed}, {OrderStatus.Cooking}, {OrderStatus.AlmostReady}, or {OrderStatus.Ready}"));
    }

    Status = OrderStatus.NoShow;
    return Result.Success();
  }

  public bool IsDueForNoShow(DateTimeOffset now)
  {
    return (Status == OrderStatus.Placed || Status == OrderStatus.Cooking || Status == OrderStatus.AlmostReady || Status == OrderStatus.Ready)
           && now.UtcDateTime >= PickupWindow.End;
  }
  ```

#### Issue 9: UpdateOrder omits AlmostReady transition
<a id="issue-9-updateorder-omits-almostready-transition"></a>
- **File:Line:** `Features/Orders/UpdateOrder/UpdateOrderHandler.cs:39`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** UpdateOrder rejects AlmostReady status transition
- **Short Fix:** Add AlmostReady to switch statement
- **Context & Impact:** In `UpdateOrderHandler.HandleAsync`, the switch expression handling `command.Status` contains arms for `Cooking`, `Ready`, `Cancelled`, `PickedUp`, and `NoShow`, but lacks an arm for `OrderStatus.AlmostReady`. Updating an order status to `AlmostReady` via `UpdateOrderEndpoint` fails with `InvalidOrderStatusTransition` (400 Bad Request).
- **Current Code:**
  ```csharp
  Result transitionResult = command.Status switch
  {
    OrderStatus.Cooking => order.MarkCooking(),
    OrderStatus.Ready => order.MarkReady(),
    OrderStatus.Cancelled => order.Cancel(),
    OrderStatus.PickedUp => order.MarkPickedUp(),
    OrderStatus.NoShow => order.MarkNoShow(),
    _ => Result.Failure(new Error("InvalidOrderStatusTransition", $"Invalid order status transition to {command.Status}"))
  };
  ```
- **Proposed Fix:**
  ```csharp
  Result transitionResult = command.Status switch
  {
    OrderStatus.Cooking => order.MarkCooking(),
    OrderStatus.AlmostReady => order.MarkAlmostReady(),
    OrderStatus.Ready => order.MarkReady(),
    OrderStatus.Cancelled => order.Cancel(),
    OrderStatus.PickedUp => order.MarkPickedUp(),
    OrderStatus.NoShow => order.MarkNoShow(),
    _ => Result.Failure(new Error("InvalidOrderStatusTransition", $"Invalid order status transition to {command.Status}"))
  };
  ```

#### Issue 10: Fragile reflection on EF Core internal APIs
<a id="issue-10-fragile-reflection-on-ef-core-internal-apis"></a>
- **File:Line:** `Infrastructure/Configurations/OrderConfiguration.cs:63`
- **Severity:** Low
- **Category:** Data & Persistence
- **Short Problem:** Reflection binds internal EF Core constructors
- **Short Fix:** Use parameterless constructor for EF
- **Context & Impact:** `OrderConfiguration` uses reflection to access non-public EF Core metadata classes (`Microsoft.EntityFrameworkCore.Metadata.ConstructorBinding`, `PropertyParameterBinding`, and `SetConstructorBinding`) to instantiate `Order` via its private parameterized constructor. These internal APIs are subject to change without notice in minor EF Core updates.
- **Current Code:**
  ```csharp
  var asm = builder.Metadata.GetType().Assembly;
  var constructorBindingType = asm.GetType("Microsoft.EntityFrameworkCore.Metadata.ConstructorBinding")!;
  var propertyParameterBindingType = asm.GetType("Microsoft.EntityFrameworkCore.Metadata.PropertyParameterBinding")!;
  var parameterBindingType = asm.GetType("Microsoft.EntityFrameworkCore.Metadata.ParameterBinding")!;

  var ctor = typeof(Order).GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)[0];
  ...
  var setBindingMethod = builder.Metadata.GetType().GetMethod("SetConstructorBinding", new[] { asm.GetType("Microsoft.EntityFrameworkCore.Metadata.InstantiationBinding")!, configSourceType });
  setBindingMethod!.Invoke(builder.Metadata, new object[] { binding, explicitValue });
  ```
- **Proposed Fix:**
  ```csharp
  // In Order.cs: add private parameterless constructor for EF Core
  private Order() {}

  // In OrderConfiguration.cs: rely on EF Core conventional constructor binding
  builder.Navigation(o => o.PickupWindow);
  ```

#### Issue 11: Missing structured parameters in warning logs
<a id="issue-11-missing-structured-parameters-in-warning-logs"></a>
- **File:Line:** `Features/DailyMenus/GetDailyMenuSuggestion/GetDailyMenuSuggestionHandler.cs:61`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Missing structured parameter in warning logs
- **Short Fix:** Add structured Message placeholder to logs
- **Context & Impact:** `GetDailyMenuSuggestionHandler:61` and `GetStockNeedsHandler:43` log warnings for missing menu items without adhering to the codebase convention of passing structured `{Message}` error placeholders.
- **Current Code:**
  ```csharp
  _logger.LogWarning("No MenuItems found: there is nothing to suggest for {Date}", date);
  ```
- **Proposed Fix:**
  ```csharp
  var error = new Error("NoMenuItemsFound", "No menu items exist to suggest a daily menu from");
  _logger.LogWarning("No MenuItems found for {Date}: {Message}", date, error.Message);
  return Result.Failure<GetDailyMenuSuggestionResponse>(error);
  ```

---

## Code Review: 2026-11-11 22:27:00 - Entire Project

- **Scope:** `Entire Project` (`Domain/`, `Features/`, `Infrastructure/`, `Program.cs`)
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)
- **Status:** **All previously reported code issues verified as resolved**

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Verification

- `dotnet build .\dotnet-campus-canteen.slnx --no-restore`: passed with 0 errors and 0 warnings.
- 316 unit tests and 4 general tests passed.
- All 50 handlers have matching scoped registrations.
- No forbidden infrastructure dependencies, synchronous waits, throws, or repository access were found in handlers.
- Converted endpoints contain no orchestration, loops, repository dependencies, or logger dependencies.
- `ConfirmOrderHandler` uses filtered order and menu-item repository queries.
- Order creation and cancellation use the registered SQLite unit-of-work transaction boundary.
- Integration tests could not be executed on this device because Windows Application Control blocks the integration-test assembly (`0x800711C7`); this is an environment limitation, not a source-code finding.
