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

---

## Code Review: 2026-12-02 10:30:00 - Task 1 (Order notification port + contract)

- **Scope:** `Features/Orders/Notifications/` (`IOrderStatusNotifier.cs`, `NoOpOrderStatusNotifier.cs`, `OrderStatusChangedNotification.cs`) and the `HandlerExtensions.cs` registration edit.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 1 scope:

- **Architecture & CQRS:** The port and payload live in the `Features/Orders/Notifications/` vertical slice, consistent with the existing feature layout. The record depends on `Domain.Orders.Order`/`OrderStatus` (an outward Features→Domain reference that the codebase already uses everywhere); no inward domain dependency is introduced. The no-op is registered with `TryAddSingleton` so the SignalR implementation can override it later without a double-registration.
- **Error Handling & Results:** `OrderStatusChangedNotification.From` guards its argument with `ArgumentNullException.ThrowIfNull`, matching the domain's existing null-guard style. The port's XML doc states the contract that implementations must never throw back into a handler (enforced at the call site in Task 2).
- **Performance & Async:** No I/O or allocation concerns; the no-op returns `Task.CompletedTask`.
- **Code Style & Logging:** Production files use the surrounding 2-space indentation; the unit test file uses the test project's 4-space convention. `sealed` applied to the no-op and the test class. No unused usings.

No behavior change yet: with the no-op default registered, all existing paths are unaffected.

---

## Code Review: 2026-12-02 11:05:00 - Task 2 (Notify from single-order transition handlers)

- **Scope:** `ConfirmOrderHandler`, `MarkOrderReadyHandler`, `MarkOrderPickedUpHandler`, `MarkOrderNoShowHandler`, `CancelOrderHandler`, and the shared `Features/Orders/Notifications/OrderStatusNotifierExtensions.cs` helper.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 2 scope:

- **Architecture & CQRS:** Notification is raised inside the CQRS handlers (never in endpoints). The one repeated "notify after persist, log-and-swallow" pattern is centralized in `OrderStatusNotifierExtensions.NotifyStatusChangedSafelyAsync`, so the five handlers share one correct implementation instead of five copies of a try/catch.
- **Error Handling & Results:** Every handler notifies only on the success path, after a successful `UpdateAsync` (and, for `CancelOrderHandler`, after the full persistence/unit-of-work result is confirmed successful). Failure paths return before notifying. The helper swallows any notifier exception and logs it with the `{Message}` structured placeholder — a committed transition is never failed by a transport error.
- **Performance & Async:** The notification is `await`ed (no sync-over-async), one call per command, no loops or N+1.
- **Data & Persistence:** No new writes; the notifier is read-only with respect to the database. `CancelOrderHandler`'s notification is placed after the transactional `persistenceResult` success check, so a rolled-back cancel does not notify.
- **Code Style & Logging:** Constructor injection matches the existing style; `TimeProvider` was added to `MarkOrderReadyHandler` (which lacked one) to stamp `OccurredAt`. New test doubles (`FakeOrderStatusNotifier`, `FakeOrderRepository.UpdateResult`) follow the existing fake conventions.

Behavior is unchanged in production until the SignalR implementation replaces the no-op notifier (Task 5); with the no-op default, these calls are harmless.

---

## Code Review: 2026-12-02 11:40:00 - Task 3 (Notify from bulk/background handlers)

- **Scope:** `MarkAlmostReadyOrdersHandler`, `ProcessExpiredOrdersHandler`.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 3 scope:

- **Architecture & CQRS:** The notification is raised inside each handler's existing per-order loop, after `marked.Add(order.Id)`, reusing the shared `NotifyStatusChangedSafelyAsync` helper from Task 2. No endpoint logic, no new orchestration.
- **Error Handling & Results:** Each loop already `continue`s past a failed domain transition or a failed `UpdateAsync` before reaching the notify call, so only orders that were both transitioned and persisted are notified. The two new "update fails ⇒ no notify" tests confirm this. The helper swallows a per-order notifier exception, so one failing notification cannot abort the rest of the batch.
- **Performance & Async:** `await`ing the notify inside the loop mirrors the existing `await _repo.UpdateAsync(order)` in the same loop; acceptable for a background/batch job (not a hot request path).
- **Code Style & Logging:** Constructor injection and logging conventions match Task 2. Test files updated to the new signatures; `ProcessExpiredOrdersHandlerTests` refactored to a shared `CreateHandler` helper rather than three inline constructions.

Behavior unchanged in production until the SignalR implementation replaces the no-op notifier (Task 5).

---

## Code Review: 2026-12-02 12:20:00 - Task 4 (SignalR order hub + authorization)

- **Scope:** `Infrastructure/Notifications/OrderStatusHub.cs`, `Infrastructure/Notifications/OrderNotificationGroups.cs`, `Program.cs` (AddSignalR + MapHub), `Infrastructure/Authentication/AuthenticationExtensions.cs` (JWT `OnMessageReceived`), and the integration-test harness changes.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 4 scope:

- **Architecture & CQRS:** The hub and the group/claim helper live under `Infrastructure/Notifications/`, consistent with the other infrastructure concerns. Group naming (`student:{id}`), the client method name, and the subject-claim resolution are centralized in `OrderNotificationGroups` so the join side (hub) and the send side (Task 5 notifier) cannot drift apart.
- **Error Handling & Results:** `OnConnectedAsync` tolerates a missing subject claim by logging and leaving the connection open (it simply receives nothing) instead of throwing. `Context.User!` is sound because `[Authorize(Policy = Authenticated)]` guarantees an authenticated principal before the hub executes.
- **Security:** The hub requires an authenticated user (verified by the two integration tests: student connects, anonymous is refused). The JWT `OnMessageReceived` reads the `access_token` query string **only** for `/hubs/orders` (SignalR WebSocket connections cannot send an Authorization header); all other requests continue to use the Authorization header exclusively. The token is still fully validated (issuer/audience/lifetime) — only its source changes for the hub path.
- **Data & Persistence:** No database involvement; the hub is push-only and exposes no server-callable methods.
- **Code Style & Logging:** Structured logging with `{ConnectionId}` / `{StudentId}`; hub is `sealed`. The test harness additions (`CreateHubConnection`, optional `X-Test-Subject`) are backward-compatible — existing authorization tests pass unchanged because the subject header defaults to the previous `test-{role}` value.

Note: SignalR server types come from the `Microsoft.NET.Sdk.Web` shared framework (no package reference added to the web project). The integration test project references `Microsoft.AspNetCore.SignalR.Client` 10.0.14 (not 10.0.0, which carries advisory GHSA-334f-vvp4-7g6p).

---

## Code Review: 2026-12-02 13:00:00 - Task 5 (SignalR notifier implementation + activation)

- **Scope:** `Infrastructure/Notifications/SignalROrderStatusNotifier.cs`, `NotificationOptions.cs`, `NotificationExtensions.cs`, `Program.cs` (AddOrderNotifications), and the end-to-end delivery test.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 5 scope:

- **Architecture & CQRS:** `SignalROrderStatusNotifier` is an infrastructure implementation of the `IOrderStatusNotifier` Features port; handlers remain decoupled from SignalR. `AddOrderNotifications` follows the project's one-extension-per-concern registration style and overrides the `AddFeatureHandlers` no-op via `services.Replace` only when `Notifications:Enabled`.
- **Error Handling & Results:** The notifier guards its argument; the send is awaited inside the Task 2 safe wrapper, so a transport exception is logged and swallowed and never fails a committed transition. Group-scoped delivery means a student only ever receives their own events (proved by the "different student receives nothing" test).
- **Performance & Async:** A single group `SendAsync` per transition; no loops or blocking. `IHubContext` (singleton) injected into the singleton notifier — lifetimes are consistent.
- **Data & Persistence:** None; the notifier does not touch the database.
- **Code Style & Logging:** Options class mirrors `ReadyTimeOptions`; `sealed` notifier; consistent naming. `Notifications:Enabled` defaults to true and is documented.

Verified: 46 Orders integration tests pass with the live notifier active (sends to zero connected clients are a harmless no-op), and the two delivery tests confirm one event per transition in order plus cross-student isolation.

---

## Code Review: 2026-12-02 13:30:00 - Task 6 (Heuristic ready-time estimator)

- **Scope:** `Infrastructure/ReadyTimes/HeuristicReadyTimeEstimator.cs`.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 6 scope:

- **Architecture & CQRS:** Implements the existing `IReadyTimeEstimator` port and sits beside `SdcaReadyTimeEstimator` in `Infrastructure/ReadyTimes/`. No DI wiring yet — that is Task 7 — so nothing in production changes.
- **Validation & Invariants:** Null-guards the input, clamps negative item/ingredient/queue counts to zero, floors the prediction at `MinimumMinutes`, and returns an ordered interval (`From <= To`, `From >= MinimumMinutes`). All verified by unit tests, including an exact linear-formula assertion.
- **Error Handling & Results:** Pure, synchronous, no native code, no training, never throws for valid input — the properties a fallback needs so it works when ML.NET cannot load.
- **Correctness / Maintainability:** Coefficients mirror `SyntheticPreparationTimeGenerator` (base 3.0, 1.2/item, 0.5/ingredient, 0.9/queued, +3.0 rush) so the heuristic's output lands on the same scale as the model's training data, and it reuses `SyntheticPreparationTimeGenerator.IsRushHour` so the rush-hour definition cannot drift from the model's.
- **Code Style & Logging:** `sealed`, named public constants, consistent formatting. No logging needed (the decorator in Task 7 logs when the fallback engages).

9 unit tests pass (monotonicity in items/ingredients/queue, rush-hour bump, clamping, negative-input handling, exact-formula value); all ML-free, so they run on macOS where ML.NET native libs fail.

---

## Code Review: 2026-12-02 14:05:00 - Task 7 (Resilient ready-time estimator)

- **Scope:** `Infrastructure/ReadyTimes/ResilientReadyTimeEstimator.cs`, `Infrastructure/ReadyTimes/ReadyTimeExtensions.cs`.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 7 scope:

- **Architecture & CQRS:** The decorator implements the `IReadyTimeEstimator` port and is registered as the active estimator in `AddReadyTimeEstimation`. Consumers (`ConfirmOrderHandler`, `ForecastDailyMenuSuggester`) depend only on the port and are unchanged. `SdcaReadyTimeEstimator.Evaluation` is not part of the port (used only by the SDCA's own unit test), so the decorator correctly does not surface it.
- **Error Handling & Results:** The primary (SDCA) estimator is built lazily through a factory, so training that fails on missing native libraries is caught here instead of crashing DI/startup. A failure in construction or in `Estimate` logs once (`{Message}` + exception) and permanently delegates to the heuristic; the failed primary is never retried (verified by the factory-called-once and stays-on-fallback tests). Catching broad `Exception` is deliberate: a resilience boundary must survive any ML failure mode (native load, training, prediction).
- **Performance & Async:** Lazy init is guarded by a re-entrant `lock`; `Degrade` re-entering the same lock from `GetPrimaryOrNull` is safe. No blocking I/O.
- **Code Style & Logging:** `sealed`, single structured warning, clear field/state naming (`_initialized`, `_degraded`).

Verified on this machine: the SDCA (regression) path initializes successfully here, so the ConfirmOrder integration tests run through the real primary via the transparent wrapper (7 Notifications+ConfirmOrder integration tests pass). The fallback engagement itself is proven by the 5 unit tests that force construction/estimate failures. (The genuine macOS ML failure lives in the SSA Forecasting path, addressed in Task 8.)

---

## Code Review: 2026-12-02 14:45:00 - Task 8 (Resilient demand forecasting)

- **Scope:** `Infrastructure/Forecasting/ResilientDemandForecaster.cs`, `Infrastructure/Forecasting/ForecastingExtensions.cs`.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 8 scope:

- **Architecture & CQRS:** `ResilientDemandForecaster` implements the `IDemandForecaster` port and wraps `SsaDemandForecaster`. Both consumers — `GetOrderForecastHandler` (total) and `MenuItemDemandForecaster` (per product, including the `ForecastEvaluator.EvaluateAll` path) — resolve the port, so they inherit resilience with no edits. The daily-menu-suggestion path (`ForecastDailyMenuSuggester` -> `IMenuItemDemandForecaster`) is covered transitively.
- **Error Handling & Results:** On the happy path the decorator is fully transparent (two "inner works" tests), preserving the existing accuracy-based SSA-vs-baseline selection. On an ML exception it returns genuine `BaselineForecaster` output (tests assert equality), logging once. The broad `Exception` catch is the intended resilience boundary. Unlike the ready-time decorator (permanent degrade, because SDCA trains once in its constructor), this retries the inner SSA each call, which is correct because SSA fits per call and a transient failure could recover — the cost of a failure is one caught call.
- **Performance & Async:** One try/call; no added allocation on the happy path. `_warned` is a non-volatile bool; the only race effect is a few extra warning log lines, acceptable for a singleton used effectively serially (no locking overhead added).
- **Validation & Invariants:** `MinHistoryDays` delegates to the inner forecaster, so `ForecastEvaluator.CanEvaluate` gates evaluation identically to before.
- **Code Style & Logging:** `sealed`, single structured warning, concise.

Verified on this (arm64 macOS) machine: raw `SsaDemandForecasterTests` fail with the native `FftUtils` error (15 failures), yet all 14 Forecasting integration tests pass — proving the decorator catches that exact failure and serves baseline forecasts, so `/api/v1/forecast/*` returns 200 instead of 500 where ML.NET cannot run.

---

## Code Review: 2026-12-02 15:10:00 - Task 9 (SDK pin / .NET 11 baseline)

- **Scope:** `global.json` (new).
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 9 scope:

- **Build & Tooling:** `global.json` pins the SDK to `11.0.100` with `rollForward: latestMinor`, making the .NET 11 requirement explicit and reproducible while still allowing future 11.x patch/minor SDKs (but not a jump to a new major). Valid JSON; resolves to 11.0.100 via `dotnet --version`.
- **No code impact:** This is a configuration-only change. The still-`net10.0` solution builds cleanly under the pinned 11 SDK (0 warnings, 0 errors), and 78 ML-independent unit tests pass, confirming the 11 SDK is backward compatible with the current targets before any TFM change.

Environment confirmed: SDKs 10.0.401 and 11.0.100 installed; runtimes include Microsoft.NETCore.App 11.0.0. (All Task 1-8 work had in fact already been building net10 targets under the 11.0.100 SDK, since no global.json existed and the SDK floated to newest.)

---

## Code Review: 2026-12-02 15:40:00 - Task 10 (Web project -> net11.0)

- **Scope:** `dotnet-campus-canteen.csproj`.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 10 scope:

- **Build & Dependencies:** TargetFramework moved to `net11.0`. The three framework-coupled packages (`Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.EntityFrameworkCore.Sqlite`) bumped to `11.0.0` — the only stable 11.x published at migration time — with the EF Design/Sqlite versions kept identical. `Swashbuckle.AspNetCore` (10.3.0) and `Microsoft.ML.TimeSeries` (5.0.1) were deliberately held: restore succeeded without requiring a bump, so the policy of touching only framework-coupled packages holds. The EF Design package retains its `PrivateAssets=all` / `IncludeAssets` block.
- **Verification:** Restore succeeded; `dotnet build -c Release` produced the net11 assembly with 0 warnings, 0 errors. A live Development run on net11 returned 200 for `/swagger/index.html` and `/api/v1/kitchen/menuitem`, and `/api/v1/forecast/orders?days=3` returned real baseline data (the Task 8 fallback working in-process on this arm64 macOS host where SSA cannot run). App stopped afterward; no process left running.
- **Known transient state:** the three test projects still target net10 and reference this (now net11) project, so the full solution does not build until Task 11 migrates them. This is expected mid-migration and is the next task.

---

## Code Review: 2026-12-02 16:05:00 - Task 11 (Test projects -> net11.0)

- **Scope:** `dotnet-campus-canteen.UnitTests.csproj`, `dotnet-campus-canteen.IntegrationTests.csproj`, `tests/dotnet-campus-canteen.Tests.csproj`.
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 11 scope:

- **Build & Dependencies:** All three test projects moved to `net11.0`. `IntegrationTests` bumped `Microsoft.AspNetCore.Mvc.Testing` 10.0.0 -> 11.0.0, `Microsoft.AspNetCore.SignalR.Client` 10.0.14 -> 11.0.0, and `Microsoft.EntityFrameworkCore.Sqlite` -> 11.0.0; `tests/` bumped EF Sqlite -> 11.0.0. The EF Sqlite test references now match the production EF version (11.0.0) exactly, honoring the "Must match the production EF Core version exactly" comment.
- **License pin preserved:** `FluentAssertions` remains 7.2.0 in every test project (Apache 2.0 requirement), verified by grep.
- **Held packages:** `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, and `coverlet.collector` were left at their current versions — restore succeeded without requiring a bump, so the "touch only framework-coupled packages" policy holds.
- **Verification:** Full-solution restore + `dotnet build -c Release` succeeded with 0 warnings, 0 errors (no NU1903 — SignalR client at 11.0.0). 84 ML-independent unit tests run and pass on the `net11.0` runtime. The full test matrix (including ML/SQLite integration) runs in Task 12.

---

## Code Review: 2026-12-02 20:00:00 - Task 12 (Full test matrix on net11 + fallout fix)

- **Scope:** `Features/Kitchen/KitchenEndpoints.cs` (one-line endpoint registration fix); verification of the whole test matrix on net11.
- **Total Issues Found:** 1 fixed (1 High) — the daily-menu-suggestion endpoint was never routed.

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-suggestion-endpoint-never-mapped) | `Features/Kitchen/KitchenEndpoints.cs:102` | High | Architecture & CQRS | Suggestion endpoint never registered (404) | Map it on the daily browse group |

### Detailed Findings

#### Issue 1: Suggestion endpoint never mapped
<a id="issue-1-suggestion-endpoint-never-mapped"></a>
- **File:Line:** `Features/Kitchen/KitchenEndpoints.cs` (daily browse group)
- **Severity:** High
- **Category:** Architecture & CQRS
- **Short Problem:** `GetDailyMenuSuggestionEndpoint.Map` was never called anywhere, so `GET /{prefix}/dailymenus/suggestion` fell through to `GetDailyMenuByIdEndpoint` (`/{id:guid}`), which does not match the non-Guid literal "suggestion" -> 404 for every suggestion request.
- **Context & Impact:** Pre-existing bug (confirmed absent at git HEAD, not introduced by the .NET 11 migration): the handler, endpoint, and 9 integration tests existed but the route was never registered, so the feature was dead and all 9 `GetDailyMenuSuggestionTests` failed (404 instead of 200/400). Surfaced while triaging the net11 test matrix.
- **Fix applied:** Registered `GetDailyMenuSuggestionEndpoint.Map(dailyBrowseGroup)` alongside the other read-only daily-menu browse GETs. Placement matches the documented policy (v2 read-only browse -> any Authenticated; v1 anonymous). The `/{id:guid}` constraint means no route collision. All 9 suggestion tests now pass.

### net11 / EF Core 11 fallout assessment

No net11 or EF Core 11 behavioral regressions were found. Full matrix on `net11.0`:

- Unit tests: 352/376 pass; the 24 failures are exclusively the raw-SSA ML classes (`SsaDemandForecasterTests`, `MenuItemDemandForecasterTests`, `ForecastDailyMenuSuggesterTests`) failing with the known arm64 macOS native `FftUtils` error. Excluding those three classes: 340/340 pass.
- Integration tests: 221/221 pass (the forecast/suggestion endpoints work through the Task 8 resilient baseline fallback despite SSA failing natively).
- `tests/` project: 4/4 pass.
- Coverage: `--collect:"XPlat Code Coverage"` produces cobertura xml and `reportgenerator` builds the HTML report on net11.
- Part A (Notifications) 4/4 and Part B (Heuristic + Resilient decorators) 20/20 still pass on net11.

---

## Code Review: 2026-12-02 20:30:00 - Task 13 (Container + CI to .NET 11)

- **Scope:** `Dockerfile` (base images), `.github/workflows/ci.yml` (SDK version).
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 13 scope:

- **Container:** `Dockerfile` build stage `mcr.microsoft.com/dotnet/sdk:10.0 -> 11.0` and runtime stage `mcr.microsoft.com/dotnet/aspnet:10.0 -> 11.0`. Both tags confirmed to exist on MCR. The `sdk:11.0` tag tracks the latest 11.0.x SDK (>= 11.0.100), so it satisfies `global.json`'s `rollForward: latestMinor` pin.
- **CI:** `ci.yml` `dotnet-version: '10.0.x' -> '11.0.x'`. The `libomp`/MKL step is deliberately unchanged: it provisions the OS-level OpenMP native library ML.NET's MKL needs on the Linux runner and is independent of the .NET runtime version — it is in fact why the SSA tests that fail on arm64 macOS pass on CI.
- **Verification (daemon unavailable):** the Docker daemon is not running on this host, so a live `docker build` could not execute. Instead the container's substantive steps were validated locally on net11: the exact `dotnet publish -c Release /p:UseAppHost=false` from the Dockerfile succeeds and emits the framework-dependent DLL; running that published DLL on the net11 runtime boots, honors the `PORT` env var (listens on 0.0.0.0), redirects `/` -> `/swagger` (302), and serves `/swagger/index.html` (200). The image-layer assembly itself remains to be confirmed with `docker build` once a daemon is available.

---

## Code Review: 2026-12-02 21:00:00 - Task 14 (Combined migration report)

- **Scope:** `MIGRATION_NET11.md` (new documentation deliverable).
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Checklist outcome for the Task 14 scope:

- **Accuracy:** Every factual claim in the report was spot-checked against the repo: the package before/after table matches the four csproj files; `global.json` content matches; the Dockerfile base images are `sdk:11.0` / `aspnet:11.0`; CI is `11.0.x`; the daily-menu-suggestion endpoint fix is present at `KitchenEndpoints.cs:104`.
- **Completeness:** Covers all three efforts (SignalR notifications, ML resilience fallback, .NET 11 migration), the client hub contract, the package policy and held-package rationale (FluentAssertions 7.2.0 license, Swashbuckle/ML.NET held), the net11/EF11 fallout assessment (the pre-existing suggestion-endpoint 404, fixed), and a verification checklist.
- **Honesty:** The one unverified item — a live `docker build` (daemon unavailable) — is called out explicitly as an open item, with the local publish/boot validation that stands in for it.
- **No code impact:** documentation only; final `dotnet build -c Release` of the solution is 0 warnings / 0 errors on net11.

---

## Code Review: 2026-12-09 20:14:17 - Wave 0 (Outbox/RabbitMQ scaffolding)

- **Scope:** `dotnet-campus-canteen.csproj`, `dotnet-campus-canteen.UnitTests/*.csproj`, `docker-compose.yaml`, `appsettings.json`, `appsettings.Testing.json`, `dotnet-campus-canteen.UnitTests/FsCheckSmokeTests.cs`
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Wave 0 adds packages (`RabbitMQ.Client` 7.3.0 to the app, `FsCheck.Xunit` 3.6.0 to the
unit test project), a dev-only `rabbitmq:3-management` compose service on the existing
`keycloak-net` bridge network, and `RabbitMq` / `Outbox` configuration sections (disabled
in `appsettings.Testing.json`). No production code paths read these settings yet, so there
is no behavior change. Verification: `dotnet build` 0/0, `docker compose config` valid, the
FsCheck smoke property passes. Broker credentials are dev-only `guest/guest` matching the
existing throwaway-stack convention documented at the top of the compose file.

---

## Code Review: 2026-12-09 20:19:42 - Wave 1 (Domain events)

- **Scope:** `Domain/` (touched: `Domain/Common/IDomainEvent.cs`, `Domain/Common/AggregateRoot.cs`, `Domain/Orders/Events/OrderStatusChanged.cs`, `Domain/Orders/Order.cs`)
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

No issues. Notes from the checklist pass:

- **Compilation:** `dotnet build` of the app is 0 warnings / 0 errors. Integration suite (253) green, proving EF still maps `Order` with the event list ignored.
- **Invariant protection:** `Order` keeps its private constructors and `Create` factory; `AggregateRoot.Raise` is `protected`, so events can only be appended from inside the aggregate. `DomainEvents` is exposed as `IReadOnlyList` via `AsReadOnly()`, so callers cannot mutate the backing list.
- **Transition safety:** every `Raise` call sits on the success path after the state mutation and before `return Result.Success()`; all guard-failure paths return before any `Raise`, so a failed transition raises nothing. `MarkAsNoShow` delegates to `MarkNoShow` and adds no second `Raise`, so no double-raise.
- **Nullability:** `#nullable` is enabled project-wide. `IDomainEvent.OccurredAt` and `OrderStatusChanged.OccurredAt` are intentionally nullable (stamped at drain time, except `Confirm` which passes `confirmedAt`).
- **Logging:** none — the domain layer does not log, so the structured-logging rule does not apply here.

---

## Code Review: 2026-12-09 20:45:00 - Wave 3 (Typed persistence + concurrency)

- **Scope:** `Infrastructure/` and `Features/Common/` (touched: `Infrastructure/CampusCanteenDbContext.cs`, `Infrastructure/Configurations/OrderConfiguration.cs`, `Infrastructure/Configurations/StockItemConfiguration.cs`, `Infrastructure/StockItem.cs`, `Infrastructure/SqliteUnitOfWork.cs`, `Infrastructure/SqliteOrderRepository.cs`, `Infrastructure/SqliteStockRepository.cs`, `Infrastructure/SqliteDailyMenuRepository.cs`, `Infrastructure/SqliteMenuItemRepository.cs`, `Infrastructure/SqliteStudentRepository.cs`, `Infrastructure/SqliteStudentAccountRepository.cs`, `Features/Common/ErrorExtensions.cs`)
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

No issues. Notes from the checklist pass:

- **Compilation:** `dotnet build` of the app is 0 warnings / 0 errors. Integration suite 255/256 green; the single failure (`ProcessExpiredOrdersTests.Given_ExpiredOrder`) is caused by concurrent Wave 1 domain edits (returns 200 with an empty `MarkedOrderIds`) and reproduces on the pristine pre-Wave-3 `SqliteUnitOfWork`, so it is not a Wave 3 regression.
- **Data & Persistence:** SQLite has no native rowversion, so the optimistic token is an application-maintained `int Version` configured with `.IsConcurrencyToken()` (StockItem as a real property; Order as an EF shadow property so the domain class stays untouched) and incremented in `CampusCanteenDbContext.BumpConcurrencyTokens()` for every `Modified` entity before `base.SaveChangesAsync`. The bump runs after `PopulatePhoneNumberHashes()`, leaving the existing phone-hash logic intact. The `AddConcurrencyTokens` migration generates `AddColumn` for `Version` on `Orders` and `Stocks` and applies cleanly to a fresh SQLite DB; the app migrates on startup.
- **Error Handling & Results:** every Sqlite repository now has a `catch (DbUpdateConcurrencyException)` before the generic `catch (Exception)`, returning a `*Conflict` code (`OrderConflict`, `StockConflict`, etc.). `ErrorExtensions.GetKind` maps a `Conflict` suffix to `ErrorKind.Conflict` (HTTP 409); the generic catch still returns `DatabaseError` (→ Internal → rethrow → 500/ProblemDetails) for genuinely unexpected failures, so the previous safety net is preserved while a concurrent write is now a 409 instead of a 500. Catch ordering is correct (specific before generic, both before `finally` in the stock repository).
- **Performance & Async:** the process-wide write `SemaphoreSlim` in `SqliteUnitOfWork` was removed (see report for the decision); the transaction is retried a bounded number of times on `DbUpdateConcurrencyException` (ChangeTracker cleared between attempts). All awaits are proper; no sync-over-async introduced.
- **Validation & Invariants:** repository method signatures and the `Result`/`Result<T>` contract are unchanged; the generic catch was narrowed, not broadened.
- **Logging:** no new logging added in the touched infra files; the structured-logging convention is unaffected.

---

## Code Review: 2026-12-09 21:05:00 - Wave 1+3 reconciliation (orchestrator)

- **Scope:** `Domain/Orders/Order.cs`, `Infrastructure/Configurations/OrderConfiguration.cs`, `Infrastructure/SqliteOrderRepository.cs` (integration between the two parallel waves)
- **Total Issues Found:** 1 (1 High, 0 Medium, 0 Low) — **fixed**

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-shadow-concurrency-token-lost-on-detached-update) | `Infrastructure/Configurations/OrderConfiguration.cs:32` | High | Data & Persistence | Shadow concurrency token lost on detached update | Make `Version` a real `Order` property |

### Detailed Findings

#### Issue 1: Shadow concurrency token lost on detached update
<a id="issue-1-shadow-concurrency-token-lost-on-detached-update"></a>
- **File:Line:** `Infrastructure/Configurations/OrderConfiguration.cs:32`
- **Severity:** High
- **Category:** Data & Persistence
- **Short Problem:** Shadow `Version` concurrency token is lost when an order is loaded `AsNoTracking` and re-attached via `Update()`, so every detached update's WHERE clause carries a stale token and matches zero rows, throwing `DbUpdateConcurrencyException`.
- **Short Fix:** Promote the shadow `Version` to a real `Order.Version` property (private setter) so it round-trips through `AsNoTracking` loads and detached updates.
- **Context & Impact:** Wave 3 added the token as an EF **shadow** property to avoid editing the `Order` domain class (which Wave 1 was editing in parallel). Shadow properties live only in the change tracker, not on the detached POCO, so after `GetAllAsync()` (AsNoTracking) the loaded order's token is gone; `Update()` then uses the default `0` as both current and original, EF's `BumpConcurrencyTokens` advances current, and the optimistic-concurrency WHERE matches nothing. This surfaced as `ProcessExpiredOrdersTests.Given_ExpiredOrder` failing (order never marked NoShow) and would have broken **every** status-transition handler that loads then updates. Once Wave 1 merged, the reason for the shadow property (avoiding a `Domain` edit) no longer applied.
- **Current Code:**
  ```csharp
  // OrderConfiguration.cs
  builder.Property<int>("Version").IsConcurrencyToken();
  ```
- **Proposed Fix:**
  ```csharp
  // Order.cs — real property, round-trips through AsNoTracking + Update()
  public int Version { get; private set; }

  // OrderConfiguration.cs
  builder.Property(o => o.Version).IsConcurrencyToken();
  ```
- **Resolution:** Applied. `Order.Version` is now a real property; `OrderConfiguration` maps it; the column name is unchanged so the `AddConcurrencyTokens` migration/snapshot still match. Full integration suite 256/256 and the Wave 3 concurrency + last-portion tests pass.

---

## Code Review: 2026-12-09 20:57:00 - Wave 2 (Outbox write path)

- **Scope:** `Infrastructure/OutboxMessage.cs`, `Infrastructure/Configurations/OutboxMessageConfiguration.cs`, `Infrastructure/CampusCanteenDbContext.cs`, `Infrastructure/Migrations/*AddOutboxMessages*`, and the seven status handlers under `Features/Orders/` (ConfirmOrder, MarkOrderReady, MarkOrderPickedUp, MarkOrderNoShow, CancelOrder, MarkAlmostReadyOrders, ProcessExpiredOrders)
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

No issues found. Verification notes:
- **Atomicity:** `DrainDomainEventsToOutbox()` runs before `base.SaveChangesAsync`, so outbox rows are `Add`ed to the same `DbContext` and committed in the same `SaveChanges`/transaction as the aggregate change. Single-order handlers wrap `UpdateAsync` in `IUnitOfWork.ExecuteAsync`; the loop handlers wrap each per-order update in its own `ExecuteAsync` so one conflict rolls back only that order and the batch continues (`continue` on failure).
- **Concurrency token interaction:** new `OutboxMessage` rows are `Added`, not `Modified`, so `BumpConcurrencyTokens` (which only touches `Modified` entities with an int `Version`) skips them and the order's `Version` bump is unaffected.
- **Re-enqueue safety:** `ClearDomainEvents()` is called per aggregate after draining, so a second `SaveChanges` on the same context does not duplicate rows. Aggregate entries are materialized with `.ToList()` before adding outbox entities to avoid collection-modified-during-enumeration.
- **Serialization:** events are serialized via their runtime type (`domainEvent.GetType()`) so derived record fields are included; `Type = domainEvent.GetType().Name` selects the deserializer on the read path.
- **Backward compatibility:** `TimeProvider? timeProvider = null` ctor default keeps existing test and `AesEncryptionService` DbContext construction sites compiling; `IUnitOfWork? unitOfWork = null` keeps handler unit tests that omit a UoW working (persist runs inline, drain still happens inside `SaveChangesAsync`).

---

## Code Review: 2026-12-09 21:17:00 - Wave 4 (RabbitMQ relay + consumer)

- **Scope:** `Infrastructure/Messaging/`, `Program.cs`, `Infrastructure/Notifications/` (group/method usage mirrored)
- **Total Issues Found:** 2 (0 High, 0 Medium, 2 Low)
- **Status:** Reviewed; no High/Medium to fix. Low items noted with rationale.

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-consumer-uses-datetimeoffset-utcnow-fallback) | `Infrastructure/Messaging/OrderEventConsumerBackgroundService.cs:128` | Low | Code Style & Logging | Fallback OccurredAt uses `DateTimeOffset.UtcNow` not injected `TimeProvider` | Acceptable on delivery boundary; event almost always carries OccurredAt |
| [Issue 2](#issue-2-relay-orders-client-side-under-sqlite) | `Infrastructure/Messaging/OutboxRelayBackgroundService.cs:81` | Low | Data & Persistence | Oldest-first ordering applied client-side (SQLite cannot ORDER BY DateTimeOffset) | Documented; read is capped and backlog is drained each tick |

### Detailed Findings

#### Issue 1: Consumer uses DateTimeOffset.UtcNow fallback
<a id="issue-1-consumer-uses-datetimeoffset-utcnow-fallback"></a>
- **File:Line:** `Infrastructure/Messaging/OrderEventConsumerBackgroundService.cs:128`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Fallback `OccurredAt` reads the ambient clock rather than the injected `TimeProvider`.
- **Short Fix:** Left as-is intentionally.
- **Context & Impact:** The domain event's `OccurredAt` is nullable; the transport DTO's is not, so the consumer supplies a fallback when (rarely) absent. The DbContext stamps `OccurredAt` at enqueue time, so the payload almost always carries a value and the fallback is a defensive default. The consumer is a broker-driven delivery component with no `TimeProvider` dependency; injecting one only to stamp a near-impossible fallback adds coupling for no test value. Flagged for transparency, not changed.
- **Current Code:**
  ```csharp
  evt.OccurredAt ?? DateTimeOffset.UtcNow);
  ```
- **Proposed Fix:** None required; documented decision.

#### Issue 2: Relay orders client-side under SQLite
<a id="issue-2-relay-orders-client-side-under-sqlite"></a>
- **File:Line:** `Infrastructure/Messaging/OutboxRelayBackgroundService.cs:81`
- **Severity:** Low
- **Category:** Data & Persistence
- **Short Problem:** `OrderBy(OccurredAt)` and the `NextAttemptAt <= now` gate run in memory, not in SQL.
- **Short Fix:** Documented; read is bounded (`BatchSize * 4`) and the ProcessedAt filter stays in SQL.
- **Context & Impact:** The SQLite EF provider throws `NotSupportedException` for ORDER BY / comparison on `DateTimeOffset` (stored as TEXT). The relay therefore filters the translatable `ProcessedAt == null` predicate in SQL, caps the read, then orders oldest-first and applies the backoff gate client-side. The unprocessed backlog is small because each tick drains it, so the cap rarely bites; if it ever did, ordering would still be correct within the capped window. The alternative — a value conversion to a sortable column — would change the stored format and the existing migration, which is out of scope for Wave 4.
- **Current Code:**
  ```csharp
  var candidates = await dbContext.OutboxMessages
    .Where(m => m.ProcessedAt == null)
    .Take(readCap)
    .ToListAsync(cancellationToken);
  var due = candidates
    .Where(m => m.NextAttemptAt == null || m.NextAttemptAt <= now)
    .OrderBy(m => m.OccurredAt)
    .Take(Math.Max(1, _options.BatchSize))
    .ToList();
  ```
- **Proposed Fix:** None for Wave 4; a future schema change could add a sortable column.

---

## Code Review: 2026-12-09 22:40:00 - Wave 4 live-broker verification (orchestrator)

- **Scope:** `Infrastructure/Messaging/MessagingExtensions.cs`, `RabbitMqConnectionProvider.cs`, `OutboxRelayBackgroundService.cs` (found by running the broker-gated e2e test against a live RabbitMQ)
- **Total Issues Found:** 2 (2 High, 0 Medium, 0 Low) — **both fixed**

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-publisher-selected-at-registration-time-silently-drops-events) | `Infrastructure/Messaging/MessagingExtensions.cs` | High | Error Handling & Results | No-op publisher chosen under layered config → all events silently dropped | Register real publisher unconditionally; gate on IOptions at runtime |
| [Issue 2](#issue-2-publish-before-bind-race-on-topic-exchange) | `Infrastructure/Messaging/RabbitMqConnectionProvider.cs` | High | Data & Persistence | Topic exchange drops messages published before the consumer binds its queue | Declare the durable queue + binding eagerly at connection open |

### Detailed Findings

#### Issue 1: Publisher selected at registration time silently drops events
<a id="issue-1-publisher-selected-at-registration-time-silently-drops-events"></a>
- **File:Line:** `Infrastructure/Messaging/MessagingExtensions.cs`
- **Severity:** High
- **Category:** Error Handling & Results
- **Short Problem:** `AddMessaging` read `RabbitMq:Enabled` at registration time to pick `RabbitMqEventBusPublisher` vs `NoOpEventBusPublisher`. Under layered configuration (a host that adds config sources after the app's own, e.g. a test host, or any ordering where the section is not yet final) the read returned the wrong value and registered the **no-op** publisher. The relay then "published" to nothing, marked every outbox row processed, and **no event ever reached the broker** — a silent, total loss of delivery with green logs.
- **Short Fix:** Register `RabbitMqEventBusPublisher` unconditionally; make `IOptions<RabbitMqOptions>` the single runtime source of truth (the relay and consumer already self-disable from it). Caught only because the live broker test showed `publish_in = 0` on every exchange while the relay reported success.
- **Context & Impact:** The consumer self-disabled correctly from `IOptions` at runtime (it saw `Enabled = true`), but the publisher was chosen from a stale registration-time read — the two disagreed. This is exactly the class of bug a unit test with a fake publisher cannot catch; it needed the end-to-end path against a real broker.
- **Current Code:**
  ```csharp
  var rabbitOptions = configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>() ?? new();
  if (rabbitOptions.Enabled)
    services.AddSingleton<IEventBusPublisher, RabbitMqEventBusPublisher>();
  else
    services.AddSingleton<IEventBusPublisher, NoOpEventBusPublisher>();
  ```
- **Proposed Fix:**
  ```csharp
  // One runtime source of truth (IOptions). The relay only publishes when the broker is
  // enabled; the consumer self-disables otherwise, so nothing touches the broker when off.
  services.AddSingleton<RabbitMqConnectionProvider>();
  services.AddSingleton<IEventBusPublisher, RabbitMqEventBusPublisher>();
  ```
  Plus: `OutboxRelayBackgroundService` now also gates on `IOptions<RabbitMqOptions>.Enabled` so it stays idle when the broker is off.
- **Resolution:** Applied. Live e2e test passes; `publish_in` > 0 observed; normal suite still green (relay idle when disabled).

#### Issue 2: Publish-before-bind race on topic exchange
<a id="issue-2-publish-before-bind-race-on-topic-exchange"></a>
- **File:Line:** `Infrastructure/Messaging/RabbitMqConnectionProvider.cs`
- **Severity:** High
- **Category:** Data & Persistence
- **Short Problem:** Only the exchange was declared eagerly; the durable queue and its binding were declared inside the consumer's `ExecuteAsync`. A topic exchange discards any message whose routing key matches no **currently bound** queue, so an event the relay published during the window before the consumer bound its queue was lost (confirmed by the broker, because `mandatory: false`).
- **Short Fix:** Declare the durable queue and bind it to the exchange in the connection provider's one-time topology setup, so the queue exists and is bound before the first publish; messages then wait durably in the queue even if the consumer has not started consuming yet.
- **Context & Impact:** Durable-queue semantics are the whole point of the outbox-to-broker hop: the broker must hold the message until a consumer is ready. Declaring the binding only on the consumer side defeats that for the cold-start window.
- **Current Code:**
  ```csharp
  await channel.ExchangeDeclareAsync(_options.Exchange, ExchangeType.Topic, durable: true, ...);
  // queue + binding were only in the consumer
  ```
- **Proposed Fix:**
  ```csharp
  await channel.ExchangeDeclareAsync(_options.Exchange, ExchangeType.Topic, durable: true, ...);
  await channel.QueueDeclareAsync(_options.Queue, durable: true, exclusive: false, autoDelete: false, ...);
  await channel.QueueBindAsync(_options.Queue, _options.Exchange, OrderNotificationGroups.OrderStatusChangedMethod, ...);
  ```
- **Resolution:** Applied. E2e test stable across repeated runs (no flakiness). The consumer keeps its own idempotent declare/bind for reconnect resilience.

---

## Code Review: 2026-12-09 23:10:00 - Wave 5 (cutover + cleanup)

- **Scope:** `Infrastructure/Notifications/NotificationExtensions.cs`, `Features/HandlerExtensions.cs`, `Features/Orders/Notifications/OrderStatusChangedNotification.cs`, deletions under `Features/Orders/Notifications` + `Infrastructure/Notifications` + `UnitTests/TestDoubles`, `Program.cs`
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Wave 5 retires the inline fire-and-forget notifier now that delivery flows through the
outbox → RabbitMQ → consumer → SignalR path. Deleted as dead code: `IOrderStatusNotifier`,
`NoOpOrderStatusNotifier`, `SignalROrderStatusNotifier`, `OrderStatusNotifierExtensions`
(the swallow-exceptions helper), and the `FakeOrderStatusNotifier` test double — all
orphaned once the seven handlers stopped depending on the port in Wave 2. `AddOrderNotifications`
now only registers `AddSignalR()` (the hub is still mapped and the consumer pushes to it via
`IHubContext<OrderStatusHub>`); the no-op registration was removed from `AddFeatureHandlers`.
Kept deliberately: `OrderStatusChangedNotification` (the transport DTO clients listen for,
which the consumer maps to and unit tests still cover via `From`), `OrderStatusHub`, and
`OrderNotificationGroups`. The two hosted services (relay + consumer) were already registered
in `Program.cs` in Wave 4. Verification: `dotnet build` 0/0; integration 261/261; unit 363
passing (24 pre-existing ML native failures); live broker e2e still green — confirming the
consumer is now the sole delivery mechanism and no inline path remains.

---

## Code Review: 2026-12-09 23:55:00 - Wave 6 (hardening + docs)

- **Scope:** `Infrastructure/Messaging/OutboxRetentionBackgroundService.cs`, `OutboxMetrics.cs`, `OutboxOptions.cs`, `OutboxRelayBackgroundService.cs`, `OrderEventConsumerBackgroundService.cs`, `Program.cs`, `appsettings.json`, `appsettings.Testing.json`, `HOWTORUN.md`, `README.md`, and the new retention unit/property tests + second broker-gated resilience test
- **Total Issues Found:** 0 (0 High, 0 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| None | - | Clean | No issues identified in scope | No action required |

### Detailed Findings

Wave 6 adds the outbox retention sweep, minimal metrics, per-tick summary logging, and the
real-time-notifications documentation. `OutboxRetentionBackgroundService` mirrors the relay
and `AlmostReadyBackgroundService` exactly: scoped resolution per tick, a `PeriodicTimer`
driven by the injected `TimeProvider`, a per-tick try/catch, and a self-disable guard
(`Outbox:RetentionEnabled`, off in `appsettings.Testing.json`). The sweep work lives in an
internal `SweepAsync` (covered by `InternalsVisibleTo`) so unit tests drive it over a real
SQLite `CampusCanteenDbContext`. It respects the SQLite `DateTimeOffset` limitation the same
way the relay does: the SQL `WHERE` uses only the translatable `ProcessedAt != null` predicate
and caps the read with `Take(RetentionBatchSize)`, then the `ProcessedAt < cutoff` comparison
runs client-side — verified against real SQLite by the unit/property tests (a SQL-side
`DateTimeOffset` comparison would throw, so passing confirms it runs in memory). The delete is
batched so a large backlog drains over several ticks instead of loading everything.

Observability is kept proportionate: one Information summary line per relay tick
(`published {Count}`) and per sweep (`pruned {Count}`), with failures/dead-letters/nacks
already at Warning/Error — no per-row info logs in the hot path. A single
`System.Diagnostics.Metrics.Meter` (`CampusCanteen.Outbox`) exposes allocation-cheap counters
(`published`, `dead_lettered`, `consumed`, `nacked`, `pruned`); the static meter lives for the
process lifetime (standard pattern, no disposal needed) and adds nothing when no exporter
listens. `Program.cs` registers the retention service unconditionally next to the relay and
consumer; it self-disables via options, matching the established convention. Docs
(`HOWTORUN.md`, `README.md`) follow the existing tone/format and cross-link. Verification:
`dotnet build` 0/0; retention unit 7/7 + FsCheck property 1/1; both broker-gated e2e tests pass
live; integration 262/262 normal; unit 371 passing + 24 pre-existing ML.NET native failures.

---

## Code Review: 2026-12-16 17:05:00 - web (Task 0.3 — cod ridicare)

- **Scope:** `web/src/lib/orderCode.ts`, `web/src/pages/kitchen/KitchenBoard.tsx`, `web/src/pages/student/OrderPage.tsx`, `web/src/pages/student/MyOrders.tsx`, `web/src/styles.css`
- **Total Issues Found:** 2 (0 High, 0 Medium, 2 Low) — both resolved

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-redundant-font-variant-numeric) | `web/src/styles.css:900` | Low | Code Style & Logging | Duplicate `font-variant-numeric` with `.num` | Rely on shared `.num` class |
| [Issue 2](#issue-2-redundant-aria-label-on-pickup-code) | `web/src/pages/student/OrderPage.tsx:125` | Low | Code Style & Logging | `aria-label` duplicates visible label | Remove redundant `aria-label` |

### Detailed Findings

#### Issue 1: Redundant font-variant-numeric
<a id="issue-1-redundant-font-variant-numeric"></a>
- **File:Line:** `web/src/styles.css` (`.pickup-code__value`, `.order-row__code`)
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Duplicate `font-variant-numeric` with `.num`
- **Short Fix:** Rely on shared `.num` class
- **Context & Impact:** Both elements already carry the `num` class, which sets `font-variant-numeric: tabular-nums`. Repeating the property in the dedicated rules duplicates an existing convention. Resolved by removing the duplicated declarations.

#### Issue 2: Redundant aria-label on pickup-code
<a id="issue-2-redundant-aria-label-on-pickup-code"></a>
- **File:Line:** `web/src/pages/student/OrderPage.tsx:125`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** `aria-label` duplicates visible label
- **Short Fix:** Remove redundant `aria-label`
- **Context & Impact:** The container `<div>` had `aria-label="Cod ridicare"` while already rendering a visible `pickup-code__label` with the same text, causing a double announcement for screen-reader users. Resolved by removing the `aria-label`; the visible label and the `num` code remain readable.

### Notes
- `orderCode(id)` in `web/src/lib/orderCode.ts` returns exactly `` `#${id.slice(-4).toUpperCase()}` ``, identical to KitchenBoard's former local `shortCode`. KitchenBoard now imports the shared helper (one source of truth). Verified equal for lowercase hex, mixed case, short strings, and a full GUID.
- Display-only: no API calls, no validation, no new endpoints introduced.

---

## Code Review: 2026-12-16 17:08:00 - Infrastructure (Task 0.2 changes)

- **Scope:** `Infrastructure/Encryption/AesEncryptionService.cs`, `Infrastructure/SqliteStockRepository.cs`, `Infrastructure/Configurations/{DailyMenu,MenuItem,Order,Student}Configuration.cs`, new migration `RemoveRedundantPrimaryKeyIndexes`
- **Total Issues Found:** 2 (0 High, 1 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-decrypt-exception-crosses-ef-materialization) | `Infrastructure/Encryption/AesEncryptionService.cs:88` | Medium | Error Handling & Results | Decrypt throw surfaces as EF read failure | Accept as intended fail-fast; document |
| [Issue 2](#issue-2-static-stock-lock-shared-across-scopes) | `Infrastructure/SqliteStockRepository.cs:12` | Low | Data & Persistence | Static lock serializes all stock reads | Pre-existing; leave, note trade-off |

### Detailed Findings

#### Issue 1: Decrypt Exception Crosses EF Materialization
<a id="issue-1-decrypt-exception-crosses-ef-materialization"></a>
- **File:Line:** `Infrastructure/Encryption/AesEncryptionService.cs:88`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** Decrypt now throws for undecryptable values; the throw runs inside the Student phone-number EF value converter, so a corrupt/wrong-key row makes a query throw instead of returning data.
- **Short Fix:** This is the intended, correct behaviour (fail loud, do not leak ciphertext as cleartext). Verified no read path depends on silent passthrough.
- **Context & Impact:** The only caller of `Decrypt` is the `Student.PhoneNumber` value converter in `StudentConfiguration`. Values written there always pass through `Encrypt`, so a failure means genuine data corruption or a key mismatch. Throwing an `InvalidOperationException` with a clear message is safer than the previous silent return of ciphertext, which could have surfaced an encrypted (or attacker-chosen) value as a plaintext phone number. No seeder or test relies on the old passthrough (searched the solution).
- **Current Code:**
  ```csharp
  catch (FormatException ex)
  {
    throw new InvalidOperationException(
      "Value could not be decrypted: input is not valid base64 ciphertext.", ex);
  }
  // ...
  catch (CryptographicException ex)
  {
    throw new InvalidOperationException(
      "Value could not be decrypted: decryption failed, likely due to a wrong key or corrupted ciphertext.", ex);
  }
  ```
- **Proposed Fix:** No change. Accepted as the deliberate correctness fix for Task 0.2; behaviour is documented in a code comment at the top of `Decrypt`.

#### Issue 2: Static Stock Lock Shared Across Scopes
<a id="issue-2-static-stock-lock-shared-across-scopes"></a>
- **File:Line:** `Infrastructure/SqliteStockRepository.cs:12`
- **Severity:** Low
- **Category:** Data & Persistence
- **Short Problem:** `_stockLock` is `static`, so every `SqliteStockRepository` instance (registered Scoped) serializes on one process-wide semaphore. `GetAllPricesAsync` now joins that serialization.
- **Short Fix:** Pre-existing design, intentionally extended for consistency with the other stock methods (Task 0.2 requirement 3). Left as-is; flagged as a trade-off.
- **Context & Impact:** The static lock is how this repo compensates for SQLite's single-writer model and the lack of a per-request transaction around the read-modify-write stock operations. Making `GetAllPricesAsync` take the same lock removes the prior inconsistency (a price read could previously observe a torn write during a concurrent deduct). The cost is that price reads now wait behind stock writes; acceptable for this workload and consistent with `GetAllStocksAsync`.
- **Current Code:**
  ```csharp
  public async Task<IReadOnlyDictionary<Ingredient, decimal>> GetAllPricesAsync()
  {
    await _stockLock.WaitAsync();
    try
    {
      var prices = await _context.Stocks.AsNoTracking().ToDictionaryAsync(s => s.Ingredient, s => s.Price);
      return new ReadOnlyDictionary<Ingredient, decimal>(prices);
    }
    finally
    {
      _stockLock.Release();
    }
  }
  ```
- **Proposed Fix:** No change. Matches the established pattern in `GetAllStocksAsync`; a per-instance or reader/writer lock would be a larger refactor outside this task's scope.

---

## Code Review: 2026-12-16 17:09:00 - RON-first backend (Domain, Features/MenuItems, Features/Reports, Infrastructure/DataSeeding)

- **Scope:** `Domain/`, `Features/MenuItems/CreateMenuItem`, `Features/Reports/GetDailyReport`, `Infrastructure/DataSeeding` (files changed for Task 0.1)
- **Total Issues Found:** 3 (0 High, 2 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-usd-fallback-in-daily-report) | `Features/Reports/GetDailyReport/GetDailyReportHandler.cs:52` | Medium | Architecture & CQRS | USD fallback breaks RON-first | Fall back to Currency.RON |
| [Issue 2](#issue-2-nullable-currency-contract) | `Features/MenuItems/CreateMenuItem/CreateMenuItemRequest.cs:8` | Medium | Validation & Invariants | Non-null enum defaulted to USD(0) | Make Currency nullable, default RON in handler |
| [Issue 3](#issue-3-stale-dollars-comment) | `Infrastructure/DataSeeding/DataSeeder.cs:18` | Low | Code Style & Logging | Comment says "dollars" under RON-first | Reword comment to RON |

### Detailed Findings

#### Issue 1: USD Fallback in Daily Report
<a id="issue-1-usd-fallback-in-daily-report"></a>
- **File:Line:** `Features/Reports/GetDailyReport/GetDailyReportHandler.cs:52`
- **Severity:** Medium
- **Category:** Architecture & CQRS
- **Short Problem:** USD fallback breaks RON-first
- **Short Fix:** Fall back to Currency.RON
- **Context & Impact:** The daily report's empty-orders branch reported USD, the same stale default that Order.Total used. Under a RON-first backend a report with no valid orders would advertise a non-canonical currency. Fixed to match the canonical default.
- **Current Code:**
  ```csharp
  var currency = validOrders.Count > 0 ? validOrders[0].Total.Currency : Currency.USD;
  ```
- **Proposed Fix:**
  ```csharp
  // RON is the canteen's canonical default currency; use it when there are no orders.
  var currency = validOrders.Count > 0 ? validOrders[0].Total.Currency : Currency.RON;
  ```

#### Issue 2: Nullable Currency Contract
<a id="issue-2-nullable-currency-contract"></a>
- **File:Line:** `Features/MenuItems/CreateMenuItem/CreateMenuItemRequest.cs:8`
- **Severity:** Medium
- **Category:** Validation & Invariants
- **Short Problem:** Non-null enum defaulted to USD(0)
- **Short Fix:** Make Currency nullable, default RON in handler
- **Context & Impact:** A non-nullable `Currency` enum binds an omitted JSON field to the zero value (`USD`), silently contradicting the RON-first requirement. Making the request/command `Currency?` lets the handler apply an explicit RON default while preserving any caller-supplied currency.
- **Current Code:**
  ```csharp
  public record class CreateMenuItemRequest(decimal Price, Currency Currency, string Name, ...);
  // handler: var price = new Price(command.Price, command.Currency);
  ```
- **Proposed Fix:**
  ```csharp
  public record class CreateMenuItemRequest(decimal Price, Currency? Currency, string Name, ...);
  // handler:
  var currency = command.Currency ?? Currency.RON;
  var price = new Price(command.Price, currency);
  ```

#### Issue 3: Stale "dollars" Comment
<a id="issue-3-stale-dollars-comment"></a>
- **File:Line:** `Infrastructure/DataSeeding/DataSeeder.cs:18`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Comment says "dollars" under RON-first
- **Short Fix:** Reword comment to RON
- **Context & Impact:** The seed ingredient-price comment still named dollars after menu items moved to RON. No runtime effect; reworded for consistency.
- **Current Code:**
  ```csharp
  // Seed ingredient price: random in [PriceBase, PriceBase + PriceSpan) dollars, rounded to PriceDecimals.
  ```
- **Proposed Fix:**
  ```csharp
  // Seed ingredient price: random in [PriceBase, PriceBase + PriceSpan) RON, rounded to PriceDecimals.
  ```

---

## Code Review: 2026-12-16 17:34:00 - Order payment gate (Wave 1 Task 1.1)

- **Scope:** `Domain/Orders`, `Features/Orders/CreateOrder`, `Infrastructure/Configurations/OrderConfiguration.cs`, `Infrastructure/Migrations/20261216153049_AddOrderPaymentMethod.cs`
- **Total Issues Found:** 3 (0 High, 1 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-create-does-not-validate-paymentmethod-enum) | `Domain/Orders/Order.cs:66` | Medium | Validation & Invariants | Out-of-range PaymentMethod silently placed | Validate enum, fail fast (FIXED) |
| [Issue 2](#issue-2-sql-default-constraint-left-on-column) | `Infrastructure/Migrations/20261216153049_AddOrderPaymentMethod.cs:17` | Low | Data & Persistence | Backfill default persists as column default | Accept as harmless backfill |
| [Issue 3](#issue-3-paymentmethod-not-exposed-in-response) | `Features/Orders/CreateOrder/CreateOrderResponse.cs:1` | Low | Code Style & Logging | Response omits PaymentMethod/AwaitingPayment unclear to client | Out of scope; Wave 2/4 |

### Detailed Findings

#### Issue 1: Create does not validate PaymentMethod enum
<a id="issue-1-create-does-not-validate-paymentmethod-enum"></a>
- **File:Line:** `Domain/Orders/Order.cs:66`
- **Severity:** Medium
- **Category:** Validation & Invariants
- **Short Problem:** An out-of-range `(PaymentMethod)99` cast is treated as non-Card and silently yields a Placed order.
- **Short Fix:** Reject undefined enum values in `Create` with an `InvalidOrder` error. **Resolution: FIXED** — `Create` now returns `InvalidOrder` for any value failing `Enum.IsDefined`, covered by `OrderPaymentTests.Given_UndefinedPaymentMethod_When_CreatingOrder_Then_ReturnsInvalidOrder`.
- **Context & Impact:** `Status = paymentMethod == PaymentMethod.Card ? AwaitingPayment : Placed` treats every non-Card value (including an undefined cast) as cash. A corrupt or forged value would bypass the payment gate. The command layer only ever passes `Cash`/`Card`, so impact today is low, but the domain factory should defend its own invariant rather than trust callers.
- **Current Code:**
  ```csharp
  public static Result<Order> Create(..., PaymentMethod paymentMethod = PaymentMethod.Cash)
  {
    // ...no validation of paymentMethod...
    return Result.Success(new Order(id, studentId, pickupWindow, linesList, paymentMethod));
  }
  ```
- **Proposed Fix:**
  ```csharp
  if (!Enum.IsDefined(paymentMethod))
  {
    return Result.Failure<Order>(new Error("InvalidOrder", $"Unknown PaymentMethod: {paymentMethod}"));
  }
  ```

#### Issue 2: SQL default constraint left on column
<a id="issue-2-sql-default-constraint-left-on-column"></a>
- **File:Line:** `Infrastructure/Migrations/20261216153049_AddOrderPaymentMethod.cs:17`
- **Severity:** Low
- **Category:** Data & Persistence
- **Short Problem:** `defaultValue: "Cash"` backfills existing rows but also leaves a column default for future inserts.
- **Short Fix:** Keep as-is; EF always writes the mapped value, so the lingering default is inert and the backfill is required.
- **Context & Impact:** The requirement is to default historical rows to Cash; `AddColumn(defaultValue:"Cash")` is the simplest way SQLite backfills a non-null column. EF Core always emits the real PaymentMethod on INSERT/UPDATE, so the stored default is never used going forward. No action needed.
- **Current Code:**
  ```csharp
  migrationBuilder.AddColumn<string>(
      name: "PaymentMethod", table: "Orders",
      type: "TEXT", nullable: false, defaultValue: "Cash");
  ```
- **Proposed Fix:**
  ```csharp
  // No change: defaultValue backfills existing rows to Cash as required; EF writes the
  // real value on every persist, so the lingering column default is harmless.
  ```

#### Issue 3: PaymentMethod not exposed in response
<a id="issue-3-paymentmethod-not-exposed-in-response"></a>
- **File:Line:** `Features/Orders/CreateOrder/CreateOrderResponse.cs:1`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** A card order now returns `Status: AwaitingPayment` but the response has no PaymentMethod field, so a client can't tell why.
- **Short Fix:** Intentionally deferred; the HTTP/request/response surface is Wave 2/4, this task keeps the change surgical.
- **Context & Impact:** The DTO still reports `Status`, which already surfaces `AwaitingPayment`. Adding a PaymentMethod field or request input is explicitly out of scope for Task 1.1 (payment endpoints are later waves). Noted for the wave that builds the payment UI/API.
- **Current Code:**
  ```csharp
  public record CreateOrderResponse(Guid Id, Guid StudentId, OrderPickupWindowDto PickupWindow,
      OrderStatus Status, IReadOnlyList<OrderLineDto> Lines, OrderPriceDto Total);
  ```
- **Proposed Fix:**
  ```csharp
  // Deferred to Wave 2/4 (payment HTTP surface). Status already reports AwaitingPayment.
  ```

---

## Code Review: 2026-12-16 17:50:00 - Wave 1 Task 1.2 (AwaitingPayment kitchen/crowding)

- **Scope:** `Features/Orders/GetOrders`, `Infrastructure/SqliteOrderRepository.cs`, `Domain/Orders/IOrderRepository.cs`, `Domain/Orders/PickupWindowAvailabilityService.cs`, `Features/Orders/ProcessExpiredOrders` (changed files only)
- **Total Issues Found:** 2 (0 High, 1 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-daily-report-counts-unpaid-revenue) | `Features/Reports/GetDailyReport/GetDailyReportHandler.cs:49` | Medium | Validation & Invariants | Daily report revenue may include unpaid card orders | Exclude AwaitingPayment from revenue/validOrders (out of this task's scope) |
| [Issue 2](#issue-2-in-memory-pickup-window-filter) | `Infrastructure/SqliteOrderRepository.cs:87` | Low | Performance & Async | Non-Cancelled orders loaded then filtered in memory | Pre-existing; PickupWindow is a JSON column, acceptable |

### Detailed Findings

#### Issue 1: Daily report counts unpaid revenue
<a id="issue-1-daily-report-counts-unpaid-revenue"></a>
- **File:Line:** `Features/Reports/GetDailyReport/GetDailyReportHandler.cs:49`
- **Severity:** Medium
- **Category:** Validation & Invariants
- **Short Problem:** Daily report revenue may include unpaid card orders
- **Short Fix:** Exclude AwaitingPayment from revenue/validOrders
- **Context & Impact:** `validOrders` is `dayOrders.Where(o => o.Status != OrderStatus.Cancelled)`, so an unpaid card order (AwaitingPayment) now contributes to `totalRevenue` and items-sold. This overstates revenue for orders the canteen has not been paid for. This slice is intentionally NOT changed by Task 1.2 (its scope is the kitchen board + crowding); flagged for a follow-up (Wave 2 payment/reporting) so the change stays minimal and query-focused as instructed.
- **Current Code:**
  ```csharp
  var validOrders = dayOrders.Where(o => o.Status != OrderStatus.Cancelled).ToList();
  decimal totalRevenue = validOrders.Sum(o => o.Total.Value);
  ```
- **Proposed Fix:**
  ```csharp
  // Revenue should count only orders that are paid/placed, not AwaitingPayment card orders.
  var validOrders = dayOrders
      .Where(o => o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.AwaitingPayment)
      .ToList();
  ```

#### Issue 2: In-memory pickup-window filter
<a id="issue-2-in-memory-pickup-window-filter"></a>
- **File:Line:** `Infrastructure/SqliteOrderRepository.cs:87`
- **Severity:** Low
- **Category:** Performance & Async
- **Short Problem:** Non-Cancelled orders loaded then filtered in memory
- **Short Fix:** Pre-existing behavior; acceptable because PickupWindow is a JSON column
- **Context & Impact:** `GetActiveByPickupDateRangeAsync` materializes all non-Cancelled orders and filters the pickup window client-side. This is pre-existing (PickupWindow.Start lives in a JSON column that cannot be translated to SQL here) and Task 1.2 only added documentation. No behavioral change; left as-is.
- **Current Code:**
  ```csharp
  var activeOrders = await _context.Orders
    .AsNoTracking()
    .Where(o => o.Status != OrderStatus.Cancelled)
    .ToListAsync();
  return activeOrders
    .Where(o => o.PickupWindow.Start >= fromInclusive && o.PickupWindow.Start < toExclusive)
    .ToList()
    .AsReadOnly();
  ```
- **Proposed Fix:**
  ```csharp
  // No change in this task. Revisit only if order volume makes the in-memory window filter costly.
  ```

---

## Code Review: 2026-12-16 17:52:00 - Wave 1 Task 1.3 Exchange Rate

- **Scope:** `Infrastructure/ExchangeRates`, `Infrastructure/Configurations/CachedExchangeRateConfiguration.cs`, `Domain/MenuItems/ICurrencyConverter.cs`, `Program.cs` (registration), appsettings sections
- **Total Issues Found:** 3 (0 High, 1 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-unguarded-startup-refresh-leaks-cancellation) | `Infrastructure/ExchangeRates/ExchangeRateRefreshBackgroundService.cs:46` | Medium | Error Handling & Results | Startup refresh OCE escapes ExecuteAsync | Move immediate refresh inside try/catch |
| [Issue 2](#issue-2-sync-over-async-in-converter) | `Infrastructure/ExchangeRates/CachedRateCurrencyConverter.cs:53` | Low | Performance & Async | Sync-over-async store read | Documented, bounded local SQLite read |
| [Issue 3](#issue-3-provider-uses-default-timeprovider-indirectly) | `Infrastructure/ExchangeRates/EfExchangeRateStore.cs:18` | Low | Data & Persistence | GetLatest relies on unique index, not ordering | Documented single-row invariant |

### Detailed Findings

#### Issue 1: Unguarded Startup Refresh Leaks Cancellation
<a id="issue-1-unguarded-startup-refresh-leaks-cancellation"></a>
- **File:Line:** `Infrastructure/ExchangeRates/ExchangeRateRefreshBackgroundService.cs:46`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** Startup refresh OCE escapes ExecuteAsync
- **Short Fix:** Move immediate refresh inside try/catch
- **Context & Impact:** The immediate "refresh once on boot" call runs before the `try` block that swallows `OperationCanceledException`, and `RefreshOnceAsync` rethrows OCE. If the host shuts down during the very first refresh, the OCE escapes `ExecuteAsync` as a faulted hosted service instead of a clean shutdown.
- **Current Code:**
  ```csharp
  await RefreshOnceAsync(stoppingToken);

  using var timer = new PeriodicTimer(interval, _timeProvider);
  try
  {
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
      await RefreshOnceAsync(stoppingToken);
    }
  }
  catch (OperationCanceledException) { }
  ```
- **Proposed Fix:**
  ```csharp
  using var timer = new PeriodicTimer(interval, _timeProvider);
  try
  {
    await RefreshOnceAsync(stoppingToken); // immediate boot refresh, now guarded
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
      await RefreshOnceAsync(stoppingToken);
    }
  }
  catch (OperationCanceledException) { }
  ```

#### Issue 2: Sync-Over-Async in Converter
<a id="issue-2-sync-over-async-in-converter"></a>
- **File:Line:** `Infrastructure/ExchangeRates/CachedRateCurrencyConverter.cs:53`
- **Severity:** Low
- **Category:** Performance & Async
- **Short Problem:** Sync-over-async store read
- **Short Fix:** Keep; bounded local SQLite read, memoized per scope
- **Context & Impact:** `ICurrencyConverter.RonToEur` is synchronous to match the Wave 0 static `CurrencyConversion.RonToEur` contract, so it blocks on the async store read via `GetAwaiter().GetResult()`. The read is a single indexed local SQLite lookup and is memoized once per scope, so the blocking window is tiny and bounded; changing the public converter signature to async would ripple into every display DTO. Accepted with a comment rather than changed.
- **Current Code:**
  ```csharp
  var cached = _store.GetLatestAsync(...).GetAwaiter().GetResult();
  ```
- **Proposed Fix:**
  ```csharp
  // Kept: sync contract mirrors CurrencyConversion.RonToEur; read is a single indexed
  // local SQLite lookup, memoized per scope, never a network call.
  var cached = _store.GetLatestAsync(...).GetAwaiter().GetResult();
  ```

#### Issue 3: GetLatest Relies on Unique Index, Not Ordering
<a id="issue-3-provider-uses-default-timeprovider-indirectly"></a>
- **File:Line:** `Infrastructure/ExchangeRates/EfExchangeRateStore.cs:18`
- **Severity:** Low
- **Category:** Data & Persistence
- **Short Problem:** GetLatest returns first row without ordering
- **Short Fix:** Documented single-row-per-pair invariant
- **Context & Impact:** An earlier version ordered by `FetchedAt` descending, which SQLite cannot translate for `DateTimeOffset` (throws `NotSupportedException`). Since the unique index on `(Base, Quote)` guarantees exactly one row per pair, `FirstOrDefaultAsync` on the pair filter is correct and avoids the unsupported ORDER BY. Documented so the invariant is explicit.
- **Current Code:**
  ```csharp
  return await _dbContext.CachedExchangeRates
    .AsNoTracking()
    .FirstOrDefaultAsync(r => r.Base == baseCurrency && r.Quote == quoteCurrency, cancellationToken);
  ```
- **Proposed Fix:**
  ```csharp
  // One logical row per pair (unique index on Base+Quote), so no ordering is needed.
  return await _dbContext.CachedExchangeRates
    .AsNoTracking()
    .FirstOrDefaultAsync(r => r.Base == baseCurrency && r.Quote == quoteCurrency, cancellationToken);
  ```

---

## Code Review: 2026-12-16 18:28:00 - Wave 2 Task 2.1 (Payments)

- **Scope:** `Domain/Payments`, `Infrastructure/Payments`, `Infrastructure/SqlitePaymentRepository.cs`, `Infrastructure/Configurations/PaymentConfiguration.cs`, `Features/Payments`, `Features/Orders/CreateOrder`, `Features/Reports/GetDailyReport`, `Infrastructure/Migrations/*_AddPayments.cs`
- **Total Issues Found:** 3 (0 High, 1 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-restock-ignores-stock-write-outcome) | `Features/Payments/FailPayment/FailPaymentHandler.cs:101` | Medium | Error Handling & Results | Restock writes ignore outcome | Accept void-returning interface; rely on UoW rollback |
| [Issue 2](#issue-2-unused-currency-parameter) | `Domain/Payments/MoneyMinorUnits.cs:14` | Low | Code Style & Logging | Unused `currency` parameter | Keep for forward currency-exponent lookup; documented |
| [Issue 3](#issue-3-cash-amount-currency-source) | `Features/Orders/CreateOrder/CreateOrderHandler.cs:200` | Low | Validation & Invariants | Amount derived from order total currency | Documented: single currency per order enforced by Order.Create |

### Detailed Findings

#### Issue 1: Restock Ignores Stock Write Outcome
<a id="issue-1-restock-ignores-stock-write-outcome"></a>
- **File:Line:** `Features/Payments/FailPayment/FailPaymentHandler.cs:101`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** `AddStockAsync` returns `Task` (not `Result`), so a restock write failure is not explicitly checked.
- **Short Fix:** Keep the calls inside the UnitOfWork; an exception aborts and rolls back the whole transaction, so order/payment/stock never drift.
- **Context & Impact:** `IStockRepository.AddStockAsync` is void-returning by existing design, so the handler cannot inspect a `Result`. Because the three writes (restock, order update, payment update) run inside `IUnitOfWork.ExecuteAsync`, any exception thrown by `AddStockAsync` rolls the transaction back; partial restock cannot be committed. The risk is bounded and consistent with the codebase's stock contract, so this is Medium (observation), not a defect to fix in this task.
- **Current Code:**
  ```csharp
  foreach (var (ingredient, quantity) in restock)
  {
    await _stockRepo.AddStockAsync(ingredient, quantity);
  }
  ```
- **Proposed Fix:**
  ```csharp
  // No change required: AddStockAsync throwing aborts _unitOfWork.ExecuteAsync and rolls back
  // the order + payment updates in the same transaction. If IStockRepository later exposes a
  // Result-returning restock, check it here as DeductStocksAsync is checked in CreateOrder.
  ```

#### Issue 2: Unused Currency Parameter
<a id="issue-2-unused-currency-parameter"></a>
- **File:Line:** `Domain/Payments/MoneyMinorUnits.cs:14`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** `FromDecimal(decimal, Currency)` never reads `currency` (all supported currencies use 2 decimals).
- **Short Fix:** Keep the parameter; it documents the currency-exponent assumption and is the seam for a per-currency exponent lookup later.
- **Context & Impact:** USD/EUR/RON all scale by 100, so the parameter is currently unused. Removing it would force a signature change the moment a zero- or three-decimal currency is added. Kept deliberately and documented in the XML comment.
- **Current Code:**
  ```csharp
  public static long FromDecimal(decimal amount, Currency currency)
  {
    var rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
    return (long)(rounded * 100m);
  }
  ```
- **Proposed Fix:**
  ```csharp
  // Intentionally retained: documents the 2-decimal assumption and is where a per-currency
  // exponent lookup would plug in. No change.
  ```

#### Issue 3: Cash Amount Currency Source
<a id="issue-3-cash-amount-currency-source"></a>
- **File:Line:** `Features/Orders/CreateOrder/CreateOrderHandler.cs:200`
- **Severity:** Low
- **Category:** Validation & Invariants
- **Short Problem:** Payment amount/currency is taken from `order.Total`, which reads the first line's currency.
- **Short Fix:** Safe because `Order.Create` rejects mixed-currency lines, so `order.Total.Currency` is the single order currency.
- **Context & Impact:** `order.Total` uses the first line's currency, but `Order.Create` already fails any order whose lines mix currencies, so the single-currency invariant holds before a Payment is ever created. Documented for the reader.
- **Current Code:**
  ```csharp
  var amountMinorUnits = MoneyMinorUnits.FromDecimal(order.Total.Value, order.Total.Currency);
  ```
- **Proposed Fix:**
  ```csharp
  // No change: Order.Create enforces one currency per order, so order.Total.Currency is correct.
  ```

---

## Code Review: 2026-12-16 18:39:10 - Stripe Payment Provider + Webhook (Task 2.2)

- **Scope:** `Infrastructure/Payments/{StripePaymentProvider,StripePaymentIntentClient,IStripePaymentIntentClient,PaymentExtensions,PaymentOptions}.cs`, `Features/Payments/StripeWebhook/{StripeWebhookProcessor,StripeWebhookEndpoint}.cs`, `Features/Payments/PaymentsEndpoints.cs`
- **Total Issues Found:** 2 (0 High, 0 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-streamreader-disposes-request-body) | `Features/Payments/StripeWebhook/StripeWebhookEndpoint.cs:42` | Low | Code Style & Logging | StreamReader disposes request body stream | Leave open with leaveOpen or accept (single read) |
| [Issue 2](#issue-2-generic-400-body) | `Features/Payments/StripeWebhook/StripeWebhookEndpoint.cs:51` | Low | Error Handling & Results | Empty 400 body gives caller no hint | Accepted: avoid leaking verification detail to caller |

### Detailed Findings

#### Issue 1: StreamReader Disposes Request Body
<a id="issue-1-streamreader-disposes-request-body"></a>
- **File:Line:** `Features/Payments/StripeWebhook/StripeWebhookEndpoint.cs:42`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** `using` StreamReader disposes `request.Body`
- **Short Fix:** Accepted — body is read exactly once, then the request is done
- **Context & Impact:** The `using` StreamReader disposes the underlying `HttpRequest.Body` when it leaves scope. That is harmless here because the handler reads the body once and nothing downstream reads it again (no model binding), which is exactly the raw-body posture the signature check requires. Noted only so a future change that reads the body twice is aware.
- **Current Code:**
  ```csharp
  using (var reader = new StreamReader(request.Body))
  {
    body = await reader.ReadToEndAsync(cancellationToken);
  }
  ```
- **Proposed Fix:**
  ```csharp
  // No change required. If a future reader also needs the body, call
  // request.EnableBuffering() first and pass leaveOpen: true to the StreamReader.
  ```

#### Issue 2: Generic 400 Body
<a id="issue-2-generic-400-body"></a>
- **File:Line:** `Features/Payments/StripeWebhook/StripeWebhookEndpoint.cs:51`
- **Severity:** Low
- **Category:** Error Handling & Results
- **Short Problem:** 400 returned with no detail body
- **Short Fix:** Accepted — deliberately opaque to an unauthenticated caller
- **Context & Impact:** The webhook returns a bare `BadRequest()` for a missing secret, missing/invalid signature, or a genuine command failure, giving the caller no breakdown. This is intentional: the endpoint is unauthenticated, so it must not reveal why verification failed; the real reason is logged server-side (never the body or secret). Stripe only needs the non-2xx status to retry.
- **Current Code:**
  ```csharp
  return result == StripeWebhookResult.Processed
    ? TypedResults.Ok()
    : TypedResults.BadRequest();
  ```
- **Proposed Fix:**
  ```csharp
  // No change: opaque 400 + server-side log is the correct posture for an
  // anonymous, signature-protected endpoint.
  ```

### Security Posture Verified (no findings)
- **Raw body vs model-bind:** The endpoint reads `request.Body` verbatim into a string and never model-binds the JSON; the signature is verified against those exact bytes via `EventUtility.ConstructEvent`.
- **Untrusted payload:** Nothing in the payload is trusted until the signature verifies. A missing secret, missing/empty `Stripe-Signature` header, forged signature, or malformed body all short-circuit to 400 with no command invoked.
- **Idempotency:** A duplicate succeeded/failed event whose order is no longer in the required state yields `InvalidOrderStatusTransition`/`InvalidPaymentTransition`, which the processor treats as a 200 no-op (not 400/500). Genuine failures (e.g. `OrderNotFound`, persistence error) still return 400 so Stripe retries.
- **Secrets not logged:** The provider logs only the Stripe error code/message, never the secret key or request; the webhook logs event id/type and a short reason, never the body or secrets.
- **HTTP codes:** 400 for bad/missing signature, 200 for processed or ignored (unknown type, unresolvable order, idempotent duplicate).
- **Auth exclusion:** The endpoint calls `.AllowAnonymous()` and the app sets no fallback authorization policy, so it is reachable without a JWT; authenticity comes from the Stripe signature.
- **Default stays Fake:** `Payments:Provider` defaults to `Fake`; the Stripe provider/client are registered but only constructed when `Payments:Provider = "Stripe"`, and selection fails fast when `Payments:Stripe:SecretKey` is absent. Offline dev and tests never touch Stripe.

---

## Code Review: 2026-12-16 19:25:00 - Features/Admin (Settings) + Infrastructure/Settings + consumer wirings

- **Scope:** `Features/Admin/Settings`, `Infrastructure/Settings`, the six `IOptions<T>`→`IOptionsSnapshot<T>` consumer rewirings, `Infrastructure/DatabaseExtensions.cs`, `Infrastructure/DataSeeding/DataSeedingOptions.cs`, `Program.cs` overlay wiring, `Migrations/*AddAppSettings*`
- **Total Issues Found:** 6 (1 High, 2 Medium, 3 Low) — 3 resolved, 3 documented as out-of-scope follow-ups

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-background-service-not-live) | `Features/Orders/MarkAlmostReadyOrders/AlmostReadyBackgroundService.cs:19` | High | Architecture & CQRS | Singleton captured IOptions once; ReadyTime edits not live | Re-read via IOptionsMonitor per loop |
| [Issue 2](#issue-2-no-auth-on-admin-settings) | `Features/Admin/Settings/AdminSettingsEndpoints.cs:21` | Medium | Validation & Invariants | GET/PUT settings have no RequireAuthorization | Matches v1 admin posture by design; documented |
| [Issue 3](#issue-3-no-clear-override-path) | `Infrastructure/Settings/SqliteSettingsStore.cs:30` | Medium | Data & Persistence | No way to clear/reset an override | Out of scope (overlay-only PUT); documented follow-up |
| [Issue 4](#issue-4-unbounded-capacity) | `Features/Admin/Settings/SettingsCatalog.cs:60` | Low | Validation & Invariants | MaxOrdersPerWindow upper bound int.MaxValue | Cap at a realistic ceiling (10000) |
| [Issue 5](#issue-5-uncaught-db-exception) | `Infrastructure/Settings/SqliteSettingsStore.cs:30` | Low | Error Handling & Results | Upsert DB exception escapes as raw 500 | Catch DbUpdateException, return Result failure |
| [Issue 6](#issue-6-dataseeding-not-live) | `Infrastructure/Settings/DataSeedingOverlayPostConfigure.cs:20` | Low | Code Style & Logging | DataSeeding override only affects a full reseed, not live | Documented in response for Task 3.2 |

### Detailed Findings

#### Issue 1: Background Service Not Live
<a id="issue-1-background-service-not-live"></a>
- **File:Line:** `Features/Orders/MarkAlmostReadyOrders/AlmostReadyBackgroundService.cs:19`
- **Severity:** High
- **Category:** Architecture & CQRS
- **Short Problem:** Singleton read IOptions<ReadyTimeOptions> once at construction, so a PUT to ReadyTime had no runtime effect though advertised editable.
- **Short Fix:** Inject IOptionsMonitor and re-read CurrentValue each loop iteration; poll for a re-enable instead of returning.
- **Context & Impact:** A singleton BackgroundService cannot consume IOptionsSnapshot (scoped). The service cached BackgroundCheckEnabled/interval at startup, so editing them via the new admin endpoint would not take effect without a restart — inconsistent with the per-request live overlay used everywhere else. **Resolved.**

#### Issue 2: No Auth on Admin Settings
<a id="issue-2-no-auth-on-admin-settings"></a>
- **File:Line:** `Features/Admin/Settings/AdminSettingsEndpoints.cs:21`
- **Severity:** Medium
- **Category:** Validation & Invariants
- **Short Problem:** GET/PUT /api/v1/admin/settings have no RequireAuthorization.
- **Short Fix:** Intentionally matches the existing /api/v1/admin/statistics posture (no explicit policy). The task required following the v1 admin posture and not inventing stricter auth. **Documented, not changed.** Follow-up: if the v1 admin surface adopts AuthorizationPolicies.Admin, apply it to this group too.

#### Issue 3: No Clear-Override Path
<a id="issue-3-no-clear-override-path"></a>
- **File:Line:** `Infrastructure/Settings/SqliteSettingsStore.cs:30`
- **Severity:** Medium
- **Category:** Data & Persistence
- **Short Problem:** UpsertAsync only inserts/updates; an override cannot be removed, so OverriddenKeys grows monotonically.
- **Short Fix:** Add a reset/delete path in a future slice. **Out of scope** for Task 3.1 (whole-document PUT overlay semantics); documented follow-up.

#### Issue 4: Unbounded Capacity
<a id="issue-4-unbounded-capacity"></a>
- **File:Line:** `Features/Admin/Settings/SettingsCatalog.cs:60`
- **Severity:** Low
- **Category:** Validation & Invariants
- **Short Problem:** MaxOrdersPerWindow accepted up to int.MaxValue, effectively disabling the cap.
- **Short Fix:** Bound to [1, 10000]. **Resolved.**

#### Issue 5: Uncaught DB Exception
<a id="issue-5-uncaught-db-exception"></a>
- **File:Line:** `Infrastructure/Settings/SqliteSettingsStore.cs:30`
- **Severity:** Low
- **Category:** Error Handling & Results
- **Short Problem:** A write failure threw, escaping as an unhandled 500.
- **Short Fix:** Catch DbUpdateException and return Result.Failure(new Error("DatabaseError", ...)); the handler propagates it. **Resolved.**

#### Issue 6: DataSeeding Not Live
<a id="issue-6-dataseeding-not-live"></a>
- **File:Line:** `Infrastructure/Settings/DataSeedingOverlayPostConfigure.cs:20`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** DataSeeding hours flow into IOptionsSnapshot live, but the only consumer (the seeder) runs at `--recreate-db` startup, so the effect is observed on the next reseed, not on live traffic.
- **Short Fix:** This is inherent to the seeder's lifecycle; documented in the Task 3.2 hand-off so the UI can label DataSeeding as "applies on next reseed". **Documented, no code change.**

---

## Code Review: 2026-12-16 19:30:00 - web (Task 3.2 Admin settings page)

- **Scope:** `web/src/api/client.ts`, `web/src/api/types.ts`, `web/src/pages/admin/SettingsPage.tsx`, `web/src/App.tsx`, `web/src/components/Layout.tsx`, `web/src/styles.css`
- **Total Issues Found:** 2 (0 High, 0 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-400-message-not-verbatim) | `web/src/pages/admin/SettingsPage.tsx:258` | Low | Error Handling & Results | 400 shows generic copy, not server text | Keep shared `errorMessage`; acceptable |
| [Issue 2](#issue-2-unknown-cast-for-section-index) | `web/src/pages/admin/SettingsPage.tsx:122` | Low | Code Style & Logging | Double `as unknown as` cast to index doc | Scoped cast, kept local and typed |

### Detailed Findings

#### Issue 1: 400 Message Not Verbatim
<a id="issue-1-400-message-not-verbatim"></a>
- **File:Line:** `web/src/pages/admin/SettingsPage.tsx:258`
- **Severity:** Low
- **Category:** Error Handling & Results
- **Short Problem:** A server 400 is surfaced through the shared `errorMessage(err)` helper, which maps status 400 to the generic Romanian copy "Cererea nu a putut fi procesată. Verifică datele introduse." rather than echoing the server's plain-string body.
- **Short Fix:** Keep the shared helper for consistency with every other admin page; client-side bounds mirror the server so a 400 is a rare fallback.
- **Context & Impact:** Client-side validation mirrors the documented field bounds and disables Save while invalid, so a 400 can only happen on a contract drift. Using `errorMessage` keeps error copy consistent with StockPage/ProductsPage. Verdict: intentional, no change.

#### Issue 2: Unknown Cast for Section Index
<a id="issue-2-unknown-cast-for-section-index"></a>
- **File:Line:** `web/src/pages/admin/SettingsPage.tsx:122`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** `doc[section.group] as unknown as Record<string, unknown>` is used to index section values dynamically because the per-section interfaces lack a string index signature.
- **Short Fix:** Cast is scoped to two helpers (`toFormState`, `buildPayload`) and never leaks the loose type outward; field access stays driven by the typed `SECTIONS` metadata.
- **Context & Impact:** The alternative (string index signatures on every settings interface) would weaken the public types used by `api.admin.settings`. The cast is contained and the surrounding `SECTIONS` table enforces which fields exist. Verdict: acceptable trade-off, no change.

---

## Code Review: 2026-12-16 19:40:00 - Features/ExchangeRates (Wave 4 Task 4.0)

- **Scope:** `Features/ExchangeRates/` (GetExchangeRate slice + endpoint group) plus registrations in `Features/EndpointExtensions.cs` and `Features/HandlerExtensions.cs`, and the new unit/integration tests.
- **Total Issues Found:** 2 (0 High, 0 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-double-store-read-on-live-path) | `Features/ExchangeRates/GetExchangeRate/GetExchangeRateHandler.cs:42` | Low | Performance & Async | Second store read for timestamp on Live path | Accept as intentional; single indexed local lookup |
| [Issue 2](#issue-2-source-enum-stringified-in-handler) | `Features/ExchangeRates/GetExchangeRate/GetExchangeRateHandler.cs:50` | Low | Code Style & Logging | `Source` stringified via `ToString()` in handler | Accept; guarantees string JSON contract without global config |

### Detailed Findings

#### Issue 1: Double Store Read on Live Path
<a id="issue-1-double-store-read-on-live-path"></a>
- **File:Line:** `Features/ExchangeRates/GetExchangeRate/GetExchangeRateHandler.cs:42`
- **Severity:** Low
- **Category:** Performance & Async
- **Short Problem:** Second store read for timestamp on Live path
- **Short Fix:** Accept as intentional; single indexed local lookup
- **Context & Impact:** `CachedRateCurrencyConverter.GetEffectiveRate()` already reads the cached row (memoized per scope) but does not expose `FetchedAt`. To surface the timestamp the handler reads the store a second time on the Live path only. This is one extra indexed `FirstOrDefaultAsync` against a single-row-per-pair table on a local SQLite file, never a network call, and only when a live row exists. Reusing the converter as the source of truth for rate+source (so validation/fallback logic is not duplicated) is worth the one extra lookup. Verdict: acceptable trade-off, no change.
- **Current Code:**
  ```csharp
  var effective = _converter.GetEffectiveRate();
  DateTimeOffset? fetchedAt = null;
  if (effective.Source == ExchangeRateSource.Live)
  {
    var cached = await _store.GetLatestAsync(_options.BaseCurrency, _options.QuoteCurrency);
    fetchedAt = cached?.FetchedAt;
  }
  ```
- **Proposed Fix:**
  ```csharp
  // No change. Alternative (extend ICurrencyConverter to carry FetchedAt) would widen a
  // Domain interface used widely for a display-only concern; keep the converter unchanged
  // per task constraint and read the timestamp here.
  ```

#### Issue 2: Source Enum Stringified in Handler
<a id="issue-2-source-enum-stringified-in-handler"></a>
- **File:Line:** `Features/ExchangeRates/GetExchangeRate/GetExchangeRateHandler.cs:50`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** `Source` stringified via `ToString()` in handler
- **Short Fix:** Accept; guarantees string JSON contract without global config
- **Context & Impact:** The DTO types `Source` as `string` and the handler maps the enum with `effective.Source.ToString()`. The app has no global `JsonStringEnumConverter` for HTTP responses (enums otherwise serialize as numbers), and the frontend contract requires `"Live"`/`"Fallback"` strings. Typing the field as `string` makes the wire contract explicit and independent of global JSON settings, matching the enum names exactly. Verdict: intentional, no change.
- **Current Code:**
  ```csharp
  effective.Source.ToString(), // "Live" | "Fallback"
  ```
- **Proposed Fix:**
  ```csharp
  // No change. Keeps the "Live" | "Fallback" string contract explicit for the frontend.
  ```

---

## Code Review: 2026-12-16 19:52:00 - web (Wave 4 Task 4.2 i18n + currency switcher)

- **Scope:** `web/src` (files changed by Task 4.2)
- **Total Issues Found:** 4 (1 High, 1 Medium, 2 Low) — all resolved

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-html-lang-not-updated) | `web/src/i18n/DisplaySettings.tsx:78` | High | Accessibility | `<html lang>` never updated on language change | Set `document.documentElement.lang` in the language effect |
| [Issue 2](#issue-2-money-ignores-source-currency) | `web/src/api/labels.ts:159` | Medium | Correctness | EUR display divides any source by rate | Convert only RON source; pass other currencies through |
| [Issue 3](#issue-3-rating-number-locale) | `web/src/pages/student/StudentMenu.tsx` | Low | i18n | Rating numbers hardcoded `ro-RO` | Format with the active locale |
| [Issue 4](#issue-4-status-hint-stays-romanian) | `web/src/pages/student/OrderPage.tsx:143` | Low | i18n | Shared STATUS label/hint stays RO in EN | Documented limitation; shared label map out of scope |

### Detailed Findings

#### Issue 1: html lang not updated
<a id="issue-1-html-lang-not-updated"></a>
- **File:Line:** `web/src/i18n/DisplaySettings.tsx:78`
- **Severity:** High
- **Category:** Accessibility
- **Short Problem:** `<html lang>` stayed `ro` after switching to English.
- **Short Fix:** Set `document.documentElement.lang = language` in the effect that syncs i18next.
- **Context & Impact:** Screen readers and hyphenation follow `<html lang>`; leaving it `ro` in EN mode mispronounces the UI. Resolved.

#### Issue 2: money ignores source currency
<a id="issue-2-money-ignores-source-currency"></a>
- **File:Line:** `web/src/api/labels.ts:159`
- **Severity:** Medium
- **Category:** Correctness
- **Short Problem:** EUR display converted any source amount by dividing by `ronPerEur`.
- **Short Fix:** Convert to EUR only when the source currency is RON; format non-RON sources in their own currency.
- **Context & Impact:** All converted pages pass RON today, so the bug was latent, but a non-RON item would be divided by ~5 and mislabelled. `money()` now reads the source currency and converts only RON→EUR. Resolved.

#### Issue 3: rating number locale
<a id="issue-3-rating-number-locale"></a>
- **File:Line:** `web/src/pages/student/StudentMenu.tsx` (`DishRating`)
- **Severity:** Low
- **Category:** i18n
- **Short Problem:** `toLocaleString("ro-RO")`/`toFixed(1)` rendered `4,5` under the English UI.
- **Short Fix:** Format via `localeFor(language)`.
- **Context & Impact:** Minor inconsistency; numbers now match the selected language. Resolved.

#### Issue 4: status hint stays Romanian
<a id="issue-4-status-hint-stays-romanian"></a>
- **File:Line:** `web/src/pages/student/OrderPage.tsx:143`
- **Severity:** Low
- **Category:** i18n
- **Short Problem:** `STATUS[...].label/.hint` come from the shared RO-only map in `labels.ts` and stay Romanian in EN mode.
- **Short Fix:** Documented limitation — the shared status/allergen/reason label maps in `labels.ts` are out of scope for Task 4.2 and tracked as follow-up.
- **Context & Impact:** Converting the shared domain-label maps is a larger follow-up affecting kitchen/admin pages too; left as noted follow-up.

---

## Code Review: 2026-12-16 20:10:00 - web (Task 4.1 Checkout + Stripe payment)

- **Scope:** `web/src` (files changed for cash/card checkout + Stripe payment screen)
- **Total Issues Found:** 4 (0 High, 2 Medium, 2 Low)
- **Build:** `npm run build` (tsc -b + vite build) passes with no type errors.

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-v1-anonymous-endpoint-for-paymentmethod) | `web/src/api/client.ts:214` | Medium | Architecture & CQRS | Card order uses anonymous v1 endpoint | Document; v2 drops paymentMethod, send own studentId |
| [Issue 2](#issue-2-stripe-missing-key-dead-end) | `web/src/pages/student/PaymentPage.tsx:110` | Medium | Error Handling & Results | Missing-key branch had no way out | Add abandon action to missing-key branch |
| [Issue 3](#issue-3-duplicated-confirm-poll-state-machine) | `web/src/pages/student/PaymentPage.tsx:144` | Low | Code Style & Logging | Confirm→poll→navigate duplicated | Acceptable; two distinct flows, left as-is |
| [Issue 4](#issue-4-cash-note-transient-on-refresh) | `web/src/pages/student/OrderPage.tsx:168` | Low | Code Style & Logging | Pay-at-pickup note only on nav state | Acceptable; it is a placement confirmation |

### Detailed Findings

#### Issue 1: v1 anonymous endpoint for paymentMethod
<a id="issue-1-v1-anonymous-endpoint-for-paymentmethod"></a>
- **File:Line:** `web/src/api/client.ts:214`
- **Severity:** Medium
- **Category:** Architecture & CQRS
- **Short Problem:** Card order uses anonymous v1 endpoint instead of v2 `/me/orders`.
- **Short Fix:** Documented; required because v2 drops `paymentMethod`.
- **Context & Impact:** `CreateMyOrderRequest`/`CreateMyOrderCommand`/`CreateMyOrderHandler` (the `/api/v2/me/orders` slice the web normally uses) do not carry `PaymentMethod`, so every v2 order is Cash regardless of the body. The only student-reachable endpoint that honours `paymentMethod` is `POST /api/v1/orders`, which is anonymous and takes an explicit `StudentId`. The client sends the student's own id (from `api.me()` → `me.student.id`), and the bearer token is still attached by `request()`. This is a deliberate, backend-constrained choice (no backend change allowed).
- **Resolution:** Kept, with a clear comment on `placeOrderWithPayment` explaining why v1 is used and that the method is a numeric enum on the wire.

#### Issue 2: Stripe missing-key dead-end
<a id="issue-2-stripe-missing-key-dead-end"></a>
- **File:Line:** `web/src/pages/student/PaymentPage.tsx:110`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** When a real client secret is present but `VITE_STRIPE_PUBLISHABLE_KEY` is missing, the screen only showed a message with no forward path.
- **Short Fix:** Render the abandon action alongside the message so the student can cancel the AwaitingPayment order.
- **Resolution:** Fixed — the missing-key branch now wraps the notice in `pay-panel` and includes `<PaymentActions>` (abandon). Build re-run clean.

#### Issue 3: Duplicated confirm→poll state machine
<a id="issue-3-duplicated-confirm-poll-state-machine"></a>
- **File:Line:** `web/src/pages/student/PaymentPage.tsx:144`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** `StripeCardForm` and `SimulatePayment` share a confirm→poll→navigate shape.
- **Short Fix:** Acceptable; the two paths differ (Stripe.js confirm vs confirm endpoint) and sharing a hook would add indirection for ~15 lines.
- **Resolution:** Left as-is; both reuse the shared `pollUntilPlaced` helper (single timeout definition).

#### Issue 4: Cash pay-at-pickup note transient on refresh
<a id="issue-4-cash-note-transient-on-refresh"></a>
- **File:Line:** `web/src/pages/student/OrderPage.tsx:168`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** The "pay at pickup" note is driven by router nav state (`paidCash`) and disappears on manual refresh.
- **Short Fix:** Acceptable; the `Order` DTO does not expose `paymentMethod`, so cash cannot be re-derived after refresh. The note is a post-placement confirmation, and the order total + pickup code remain visible.
- **Resolution:** Left as-is (backend DTO limitation; no backend change allowed).

### Watch-list verification (per task)
- **Publishable key**: read only from `import.meta.env.VITE_STRIPE_PUBLISHABLE_KEY` via `web/src/api/stripe.ts`; never hardcoded; documented in `web/.env.example`.
- **No confirm on real secret**: the Stripe path calls `stripe.confirmPayment(...)` then polls; it never calls `api.student.confirmPayment` (that is only the Fake/demo path).
- **Polling timeout**: `pollUntilPlaced` is bounded by `POLL_TIMEOUT_MS = 30_000` with `POLL_INTERVAL_MS = 1500`; no infinite loop; stops early on Placed/Cancelled.
- **i18n parity**: 149 keys in both `ro.json` and `en.json` (118 + 31 new `checkout` keys); verified by script.
- **Missing pk handling**: cash + Fake "simulate" work with no key; real-secret path shows a clear message plus an abandon action.

---

## Code Review: 2026-12-16 20:09:51 - Task 4.1b (CreateMyOrder PaymentMethod + order read DTOs)

- **Scope:** `Features/Me/CreateMyOrder`, `Features/Orders/GetOrders`, `Features/Orders/GetOrderById` (and the reused `Features/Orders/CreateOrder` card path, read-only)
- **Total Issues Found:** 1 (0 High, 0 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-xml-doc-omits-paymentmethod) | `Features/Me/CreateMyOrder/CreateMyOrderRequest.cs:7` | Low | Code Style & Logging | Summary says "same body as POST /orders, without StudentId" but PaymentMethod now added | Comment already added inline; summary still accurate (v1 body also has PaymentMethod) |

### Detailed Findings

#### Issue 1: XML doc wording vs new field
<a id="issue-1-xml-doc-omits-paymentmethod"></a>
- **File:Line:** `Features/Me/CreateMyOrder/CreateMyOrderRequest.cs:7`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Request summary could be read as excluding PaymentMethod.
- **Short Fix:** Inline comment on the parameter documents the numeric-enum wire format and Cash default; the "same body as POST /orders" summary remains literally true because the v1 `CreateOrderRequest` also carries an optional `PaymentMethod`.
- **Context & Impact:** No runtime impact. The parameter is self-documented and mirrors `CreateOrderRequest` exactly, so the "same body minus StudentId" statement holds. No change required.
- **Current Code:**
  ```csharp
  /// <summary>Same body as POST /orders, without StudentId: the student comes from the token.</summary>
  public record CreateMyOrderRequest(
      ...
      PaymentMethod PaymentMethod = PaymentMethod.Cash);
  ```
- **Proposed Fix:**
  ```csharp
  // No change needed: the inline parameter comment documents the Cash default and numeric wire format.
  ```

**Positive notes (no action):**
- CreateMyOrder REUSES `CreateOrderHandler` via DI (`ICommandHandler<CreateOrderCommand, CreateOrderResponse>`); the card path (Payment row + CreatePaymentIntentAsync + stock reservation inside one `IUnitOfWork`, with restock/rollback on failure) is inherited verbatim with zero duplication. This is the lowest-risk option.
- Read DTOs: `PaymentMethod` added as a defaulted parameter before the existing optional `HasFeedback`/`Feedback`, so all existing positional constructions stay valid; both `GetMyOrders` and `GetMyOrderById` inherit it through delegation and preserve it across their `with { ... }` feedback enrichment.
- Numeric-enum wire format preserved (no `JsonStringEnumConverter` introduced).
- The anonymous `/api/v1/orders` slice is untouched; `dotnet ef migrations has-pending-model-changes` reports no changes.

---

## Code Review: 2026-12-16 20:13:03 - Wave 4 Task 4.1c (web/ card-order repoint)

- **Scope:** `web/src/api/client.ts`, `web/src/api/types.ts`, `web/src/pages/student/OrderPage.tsx`, `web/src/pages/student/StudentMenu.tsx`
- **Total Issues Found:** 2 (0 High, 1 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-cash-note-ignores-navigation-success-coupling) | `web/src/pages/student/OrderPage.tsx:168` | Low | Code Style & Logging | Note now derives from order, not nav state | Confirmed intentional; keep |
| [Issue 2](#issue-2-placeorder-return-type-widened) | `web/src/api/client.ts:207` | Medium | Error Handling & Results | `placeOrder` return type changed `Order`→`CreateOrderResult` | Safe; callers use subset, verified |

### Detailed Findings

#### Issue 1: Cash Note Decoupled From Navigation Success State
<a id="issue-1-cash-note-ignores-navigation-success-coupling"></a>
- **File:Line:** `web/src/pages/student/OrderPage.tsx:168`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Pay-at-pickup note previously gated on `navState.paidCash`; now gated on fetched `order.paymentMethod === Cash && status === Placed`.
- **Short Fix:** Intentional per task; the navigation-state success toast (`cashPlacedNotice`) still uses `navState.paidCash`, so both behaviors coexist.
- **Context & Impact:** The note now renders from persisted order data, so a hard refresh keeps showing it (the task goal). The one-time success notice remains navigation-state driven (additive). No regression: a cash order only shows the note while `Placed`; once it advances (Cooking/Ready/PickedUp) the note disappears, which is correct.
- **Current Code:**
  ```tsx
  {status === OrderStatus.Placed && order.paymentMethod === PaymentMethod.Cash && (
    <div className="panel pay-at-pickup" role="status">
      <p className="pay-at-pickup__title">💶 {t("checkout.payAtPickup")}</p>
      <p className="hint">{t("checkout.payAtPickupHint")}</p>
    </div>
  )}
  ```
- **Proposed Fix:** No change required.

#### Issue 2: placeOrder Return Type Widened
<a id="issue-2-placeorder-return-type-widened"></a>
- **File:Line:** `web/src/api/client.ts:207`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** Consolidated `placeOrderWithPayment` into `placeOrder`; return type changed from `Order` to `CreateOrderResult`.
- **Short Fix:** Verified the single caller (StudentMenu) only reads `order.id` and branches on the chosen `paymentMethod`; the payment screen consumes `paymentClientSecret`/`total` from the created result. No other caller of the old plain `placeOrder` exists.
- **Context & Impact:** `/api/v2/me/orders` now returns the payment-aware shape (status + paymentMethod + paymentReference + paymentClientSecret), so `CreateOrderResult` is the accurate type. `CreateOrderResult` is a structural superset for the fields callers read, so no caller breaks. `tsc -b` passes.
- **Current Code:**
  ```ts
  placeOrder: (order: NewOrder) =>
    post<CreateOrderResult>(`/me/orders`, {
      pickupWindow: order.pickupWindow,
      lines: order.lines,
      acknowledgeAllergens: order.acknowledgeAllergens ?? false,
      ...(order.paymentMethod !== undefined ? { paymentMethod: order.paymentMethod } : {}),
    }),
  ```
- **Proposed Fix:** No change required; retained single consolidated method per task.

**Positive notes (no action):**
- Removed the Task 4.1 workaround that POSTed to anonymous `/api/v1/orders` with an explicit `studentId`. Card and cash both go through authenticated `POST /api/v2/me/orders`; the student is resolved from the bearer token.
- `paymentMethod` kept as a numeric-enum wire value (0 Cash, 1 Card), matching `OrderStatus`/`Currency`; omitted from the body when not provided so default-Cash backend behavior is preserved for any future non-payment caller.
- `Order` read type gained `paymentMethod`, so OrderPage's cash note survives a hard refresh.
- No new i18n keys needed: reused existing `checkout.payAtPickup` / `checkout.payAtPickupHint`. ro/en parity unchanged (149 keys each).
- No dependencies added; `package.json` untouched (no `npm install` run this session).

---

## Code Review: 2026-12-16 20:24:00 - Wave 5 end-to-end test (Features/EndToEnd)

- **Scope:** `dotnet-campus-canteen.IntegrationTests/Features/EndToEnd/FullProductFlowTests.cs` and the `MeTestBase` helper added for it
- **Total Issues Found:** 2 (0 High, 0 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-undisposed-derived-client) | `dotnet-campus-canteen.IntegrationTests/Features/EndToEnd/FullProductFlowTests.cs:38` | Low | Code Style & Logging | Derived WithWebHostBuilder client not disposed | Accept as existing pattern; dispose if tightened |
| [Issue 2](#issue-2-repeated-db-scope-per-assert) | `dotnet-campus-canteen.IntegrationTests/Features/EndToEnd/FullProductFlowTests.cs:52` | Low | Performance & Async | New DB scope opened per status assert | Acceptable for test readability |

### Detailed Findings

#### Issue 1: Undisposed Derived Client
<a id="issue-1-undisposed-derived-client"></a>
- **File:Line:** `dotnet-campus-canteen.IntegrationTests/Features/EndToEnd/FullProductFlowTests.cs:38`
- **Severity:** Low
- **Category:** Code Style & Logging
- **Short Problem:** Derived WithWebHostBuilder client not disposed
- **Short Fix:** Accept as the established test pattern (mirrors OrderFeedbackTests.KitchenAfter10)
- **Context & Impact:** `KitchenAfterCutoff` builds a second host via `Factory.WithWebHostBuilder(...)` to advance the clock past the 10:00 cutoff so pickup can be recorded. That derived factory/client is not explicitly disposed. The test process is short-lived and the base `DisposeAsync` tears down the primary factory; the leak is bounded to the test run and matches the existing `OrderFeedbackTests.KitchenAfter10` helper, so it is intentionally consistent rather than a new defect.
- **Current Code:**
  ```csharp
  var client = Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
  {
      foreach (var d in s.Where(d => d.ServiceType == typeof(TimeProvider)).ToList())
          s.Remove(d);
      s.AddSingleton<TimeProvider>(clock);
  })).CreateClient();
  ```
- **Proposed Fix:**
  ```csharp
  // No change made: keeps parity with the existing KitchenAfter10 helper.
  // If tightened repo-wide, track the derived WebApplicationFactory and dispose it in DisposeAsync.
  ```

#### Issue 2: Repeated DB Scope Per Assert
<a id="issue-2-repeated-db-scope-per-assert"></a>
- **File:Line:** `dotnet-campus-canteen.IntegrationTests/Features/EndToEnd/FullProductFlowTests.cs:52`
- **Severity:** Low
- **Category:** Performance & Async
- **Short Problem:** New DB scope opened per status assert
- **Short Fix:** Acceptable for test readability
- **Context & Impact:** `GetOrderStatusAsync` opens a fresh EF scope on each call, and the cash path calls it twice. For an in-memory SQLite test this is negligible and keeps each assertion reading a fresh, untracked snapshot, which is the intended behavior. No change needed.
- **Current Code:**
  ```csharp
  private async Task<OrderStatus> GetOrderStatusAsync(Guid orderId)
  {
      using var dbScope = CreateDbScope();
      var order = await dbScope.Db.Orders.AsNoTracking().FirstAsync(o => o.Id == orderId);
      return order.Status;
  }
  ```
- **Proposed Fix:**
  ```csharp
  // No change: fresh AsNoTracking reads per assertion are deliberate for an end-to-end walk.
  ```

---

## Code Review: 2026-12-16 21:41:00 - web/ (i18n, currency, Stripe payment fixes)

- **Scope:** `web/src` (files changed for Issues 1–3)
- **Total Issues Found:** 4 (0 High, 2 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-stale-stripe-return-params) | `web/src/pages/student/OrderPage.tsx:40` | Medium | Error Handling & Results | Stripe return params persist in URL | Accept behavior; notice is init-only |
| [Issue 2](#issue-2-money-bypass-in-last-minute-offers) | `web/src/pages/student/LastMinuteOffers.tsx:6` | Medium | State & Rendering | Raw money() ignored currency switch | Use useMoney() hook (fixed) |
| [Issue 3](#issue-3-permissive-translate-type) | `web/src/api/labels.ts:20` | Low | Code Style & Types | `Translate` uses `any` rest args | Documented; needed for TFunction compat |
| [Issue 4](#issue-4-always-on-blocker-hint) | `web/src/pages/student/PaymentPage.tsx` | Low | Code Style | Blocker hint shown unconditionally | Intentional static guidance note |

### Detailed Findings

#### Issue 1: Stale Stripe return params
<a id="issue-1-stale-stripe-return-params"></a>
- **File:Line:** `web/src/pages/student/OrderPage.tsx:40`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** `redirect_status`/`payment_intent` stay in the URL after a Stripe 3DS redirect return, so a manual page refresh re-shows the payment notice.
- **Short Fix:** Read the status into notice state once at mount (init-only `useState`), matching the existing `justPaid` navigation-state pattern; the live/10s poll reconciles the real order status regardless.
- **Context & Impact:** The notice is derived in the `useState` initializer, so it renders once and can be dismissed. A refresh re-derives it, but the underlying order status (from polling) is always authoritative, so there is no incorrect state — only a cosmetic re-appearance. Clearing the query string would need a `navigate(..., { replace: true })` effect; left out to keep the change minimal and avoid an extra history mutation.
- **Current Code:**
  ```tsx
  const redirectStatus = searchParams.get("redirect_status");
  // ...used only in the notice useState initializer
  ```
- **Proposed Fix:**
  ```tsx
  // No change: order status is reconciled by polling + live events; the notice is advisory only.
  ```

#### Issue 2: money() bypass in LastMinuteOffers
<a id="issue-2-money-bypass-in-last-minute-offers"></a>
- **File:Line:** `web/src/pages/student/LastMinuteOffers.tsx:6`
- **Severity:** Medium
- **Category:** State & Rendering
- **Short Problem:** The component imported the raw `money(value, currency)` from `labels.ts` (no display settings), so offer prices never converted RON→EUR and never re-rendered on a currency switch.
- **Short Fix:** Switch to `useMoney()` from `DisplaySettings`, which subscribes to the currency/language/rate context (fixed).
- **Context & Impact:** This was the Issue 2 root cause for "not-yet-picked-up" amounts: offers render inside `StudentMenu`, so active orders shared the screen with unconverted offer prices. `useMoney()` returns a memoized formatter keyed on `[currency, language, ronPerEur]`, so a context change re-renders every consumer.
- **Current Code:**
  ```tsx
  import { allergenLabel, money } from "../../api/labels";
  // ...
  <span className="price">{money(offer.offerPrice, offer.currency)}</span>
  ```
- **Proposed Fix:**
  ```tsx
  import { useMoney } from "../../i18n/DisplaySettings";
  const money = useMoney();
  <span className="price">{money(offer.offerPrice, offer.currency)}</span>
  ```

#### Issue 3: Permissive Translate type
<a id="issue-3-permissive-translate-type"></a>
- **File:Line:** `web/src/api/labels.ts:20`
- **Severity:** Low
- **Category:** Code Style & Types
- **Short Problem:** `Translate` is typed as `(...args: any[]) => unknown` to let react-i18next's heavily-overloaded `TFunction` be passed without a cast.
- **Short Fix:** Keep it, isolated behind a single `translate()` helper that `String()`-wraps the result; callers never see `any`.
- **Context & Impact:** `TFunction`'s call signature has required/variadic overloads that no hand-written narrow type satisfies by assignment. Containing the looseness in one module-private helper keeps the component call sites fully typed and avoids scattering casts.
- **Current Code:**
  ```ts
  export type Translate = (...args: any[]) => unknown;
  function translate(t: Translate, key: string, options?: Record<string, unknown>): string {
    return String(t(key, options));
  }
  ```
- **Proposed Fix:**
  ```ts
  // No change: localized looseness; all public helpers return string.
  ```

#### Issue 4: Always-on blocker hint
<a id="issue-4-always-on-blocker-hint"></a>
- **File:Line:** `web/src/pages/student/PaymentPage.tsx` (StripeCardForm)
- **Severity:** Low
- **Category:** Code Style
- **Short Problem:** The ad/content-blocker hint renders on every card-payment screen, not only when a stall is detected.
- **Short Fix:** Keep as a static advisory `hint` under the Payment Element, per the task requirement.
- **Context & Impact:** Detecting a blocked `r.stripe.com/b` beacon from JS is unreliable (the fetch is fire-and-forget inside Stripe.js). A short always-visible note is the pragmatic, non-intrusive choice and matches the task's "add a short note/hint" instruction.
- **Current Code:**
  ```tsx
  <PaymentElement />
  <p className="hint">{t("checkout.blockerHint")}</p>
  ```
- **Proposed Fix:**
  ```tsx
  // No change: static advisory note is intentional.
  ```

---

## Code Review: 2026-12-16 22:20:00 - Last-Minute Offer Claim as Order

- **Scope:** `Features/Offers/ClaimOffer`, `Features/Orders/CreateOrder/OrderPaymentPersister.cs`, `Domain/Offers/OfferClaim.cs`, `Infrastructure/Configurations/OfferClaimConfiguration.cs`, `web/src/pages/student/LastMinuteOffers.tsx`, `web/src/api/client.ts`
- **Total Issues Found:** 3 (1 High, 0 Medium, 2 Low)
- **Status:** **All 3 Issues Resolved** (Verified with `dotnet build`, `dotnet test`, `npm run build`)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix | Status |
|---|---|---|---|---|---|---|
| [Issue 1](#issue-1-offer-price-rounding-drift) | `Features/Offers/ClaimOffer/ClaimOfferHandler.cs:147` | High | Validation & Invariants | Per-unit rounding drifts charged total from advertised OfferPrice | Use exact (unrounded) unit price; round only the final total | Resolved |
| [Issue 2](#issue-2-rounding-case-untested) | `dotnet-campus-canteen.UnitTests/Features/Offers/OfferHandlersTests.cs` | Low | Validation & Invariants | Multi-portion non-even offer total untested | Add quantity>1 test asserting charged total == OfferPrice | Resolved |
| [Issue 3](#issue-3-rollback-untested-in-unit-scope) | `dotnet-campus-canteen.UnitTests/Features/Offers/OfferHandlersTests.cs` | Low | Data & Persistence | Claim+order rollback only covered by integration concurrency test | Add handler test failing a later step, asserting no orphan claim | Resolved |

### Detailed Findings

#### Issue 1: Offer Price Rounding Drift
<a id="issue-1-offer-price-rounding-drift"></a>
- **File:Line:** `Features/Offers/ClaimOffer/ClaimOfferHandler.cs:147`
- **Severity:** High
- **Category:** Validation & Invariants
- **Short Problem:** Per-unit rounding drifts the charged total from the advertised OfferPrice.
- **Short Fix:** Keep the per-unit price at full decimal precision; let the final total round once.
- **Context & Impact:** `offer.OfferPrice` is a line total. The first implementation rounded the per-unit price to 2 dp (`OfferPrice / Quantity`) and `Order.Total` then recomputed `unit × Quantity`, so for quantities > 1 with a non-even total the charged amount drifted from the price shown on the offer card by up to ±0.05 (verified across ~1.2M realistic price/quantity/discount combinations). The student would be charged a different amount than advertised.
- **Current Code (before):**
  ```csharp
  var unitOfferPrice = new Price(
    decimal.Round(offer.OfferPrice.Value / offer.Quantity, 2, MidpointRounding.AwayFromZero),
    offer.OfferPrice.Currency);
  ```
- **Proposed Fix (applied):**
  ```csharp
  // Full decimal precision, NOT pre-rounded: Order.Total = unit × Quantity rounds back to
  // exactly the advertised OfferPrice; MoneyMinorUnits rounds the final charge.
  var unitOfferPrice = new Price(offer.OfferPrice.Value / offer.Quantity, offer.OfferPrice.Currency);
  ```

#### Issue 2: Rounding Case Untested
<a id="issue-2-rounding-case-untested"></a>
- **File:Line:** `dotnet-campus-canteen.UnitTests/Features/Offers/OfferHandlersTests.cs`
- **Severity:** Low
- **Category:** Validation & Invariants
- **Short Problem:** Every existing test used quantity 1 or an evenly-divisible total, hiding the drift.
- **Short Fix:** Add a quantity-3, 3.33-each case asserting the charged total rounds to the advertised 5.00.
- **Context & Impact:** Without a non-even multi-portion case the drift regression would pass unnoticed. Added `Given_MultiPortionOfferWithUnevenTotal_When_Claim_Then_ChargedExactlyTheAdvertisedOfferPrice`.

#### Issue 3: Rollback Untested in Unit Scope
<a id="issue-3-rollback-untested-in-unit-scope"></a>
- **File:Line:** `dotnet-campus-canteen.UnitTests/Features/Offers/OfferHandlersTests.cs`
- **Severity:** Low
- **Category:** Data & Persistence
- **Short Problem:** Claim-then-order rollback was only exercised by the integration concurrency test.
- **Short Fix:** Add a handler test that fails the payment insert and asserts no claim row survives.
- **Context & Impact:** The claim row is written first inside the unit of work; a later failure must roll it back or it would orphan-block the offer line. Added `Given_OrderPersistenceFails_When_Claim_Then_NoClaimRowSurvives` with a rollback-emulating unit-of-work double.

---

## Code Review: 2026-12-16 22:20:00 - web/ Payment confirmation fix

- **Scope:** `web/src/pages/student/PaymentPage.tsx`, `web/src/pages/student/useAwaitOrderPlaced.ts` (changed files for the payment-confirmation bug)
- **Total Issues Found:** 2 (0 High, 1 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-unguarded-success-timeout-navigate) | `web/src/pages/student/PaymentPage.tsx:179` | Medium | Error Handling & Results | Success `setTimeout` navigate not cleared on unmount | Store timer id in ref, clear on unmount |
| [Issue 2](#issue-2-poll-fallback-continues-after-live-settle) | `web/src/pages/student/useAwaitOrderPlaced.ts:80` | Low | Performance & Async | Poll loop keeps one in-flight GET after live settles | Loop guard checks `settledRef` each iteration |

### Detailed Findings

#### Issue 1: Unguarded success timeout navigate
<a id="issue-1-unguarded-success-timeout-navigate"></a>
- **File:Line:** `web/src/pages/student/PaymentPage.tsx:179`
- **Severity:** Medium
- **Category:** Error Handling & Results
- **Short Problem:** 900ms success `setTimeout` could fire after the component unmounts.
- **Short Fix:** Keep the timer id in a ref and clear it in an unmount effect.
- **Context & Impact:** Both StripeCardForm and SimulatePayment show a success Notice for 900ms before navigating. Without a cleanup, an unmount in that window leaves a dangling timer that calls `navigate` on a torn-down component. Router navigate is mostly harmless, but the dangling timer is a leak and a double-navigation vector.
- **Proposed Fix:**
  ```tsx
  const successTimer = useRef<number | undefined>(undefined);
  useEffect(() => () => window.clearTimeout(successTimer.current), []);
  // ...
  successTimer.current = window.setTimeout(() => navigate(/* ... */), 900);
  ```
- **Resolution:** Applied to both forms.

#### Issue 2: Poll fallback continues after live settle
<a id="issue-2-poll-fallback-continues-after-live-settle"></a>
- **File:Line:** `web/src/pages/student/useAwaitOrderPlaced.ts:80`
- **Severity:** Low
- **Category:** Performance & Async
- **Short Problem:** When the live event wins, the poll's current in-flight GET still completes.
- **Short Fix:** The poll loop condition checks `settledRef`/`mounted` before each iteration, so at most one extra request runs and its result is a no-op in `settle`.
- **Context & Impact:** Primul semnal câștigă prin `settledRef` în `settle`; o navigare dublă e imposibilă. Costul rezidual este cel mult o cerere GET deja pornită — acceptabil.
- **Resolution:** Accepted as-is; `settle` is idempotent (first signal wins) and the loop exits at the next check.

---

## Code Review: 2026-12-16 22:40:00 - web/src/pages/student (payment confirmation race)

- **Scope:** `web/src/pages/student/useAwaitOrderPlaced.ts`, `web/src/pages/student/PaymentPage.tsx`
- **Total Issues Found:** 1 (0 High, 0 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-residual-in-flight-get-after-live-wins) | `web/src/pages/student/useAwaitOrderPlaced.ts:118` | Low | Performance & Async | Poll may keep one in-flight GET after live settles | Accepted; `settle` idempotent, loop exits next check |

### Detailed Findings

#### Issue 1: Residual In-Flight GET After Live Wins
<a id="issue-1-residual-in-flight-get-after-live-wins"></a>
- **File:Line:** `web/src/pages/student/useAwaitOrderPlaced.ts:118`
- **Severity:** Low
- **Category:** Performance & Async
- **Short Problem:** When the live event settles first, the poll's current in-flight GET still completes.
- **Short Fix:** Loop condition checks `settledRef`/`mounted` before each iteration; at most one extra request runs and its result is a no-op in `settle`.
- **Context & Impact:** The always-on live subscription usually resolves before the first poll tick. A GET already dispatched will still complete, but `settle` is idempotent (first signal wins) so no double-navigation or double-resolve occurs. Cost is at most one extra read — acceptable.
- **Current Code:**
  ```ts
  void pollOutcome(orderId, () => settledRef.current || !mounted.current).then((outcome) =>
    settle(outcome),
  );
  ```
- **Proposed Fix:**
  ```ts
  // No change: settle() first-wins guard makes the stray result harmless.
  ```

### Watch-list verification (requested by task)
- **Subscription attached before the event can arrive:** `useLiveEvent(ORDERS_HUB, "OrderStatusChanged", handler, true)` is always enabled, so the hub connection is acquired and the handler registered on mount — independent of `start()`. Reaction is gated by `waitingRef`/`orderIdRef` (refs, not async state), so a webhook arriving right after Pay is caught.
- **No double-settle:** `settledRef` guard in `settle` makes the first signal win; live and poll cannot both resolve.
- **No unresolved spinner:** `pollOutcome` always resolves (`placed`/`cancelled`/`timeout`); a final authoritative GET runs before declaring `timeout`.
- **Cleanup on unmount:** `mounted` ref flips false on unmount (stops the poll), and `useLiveEvent` unsubscribes its handler.

---

## Code Review: 2026-12-17 01:40:00 - Features/Common/Validation (Task 3.1)

- **Scope:** `Features/Common/Validation`
- **Total Issues Found:** 1 (0 High, 0 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-decorate-twice-leaves-duplicate) | `Features/Common/Validation/ValidationExtensions.cs:35` | Low | Architecture & CQRS | Decorating twice would leave a stale registration | Document single-call contract; handlers registered once |

### Detailed Findings

#### Issue 1: Decorate twice leaves duplicate
<a id="issue-1-decorate-twice-leaves-duplicate"></a>
- **File:Line:** `Features/Common/Validation/ValidationExtensions.cs:35`
- **Severity:** Low
- **Category:** Architecture & CQRS
- **Short Problem:** Calling ValidateCommand twice for the same command would remove only the last descriptor and re-add, which is fine, but a second call wraps the decorator in a decorator.
- **Short Fix:** Contract is one ValidateCommand call per command, from the single AddValidatedCommands list; handlers are registered exactly once. No code change needed.
- **Context & Impact:** Low because the only caller is AddValidatedCommands, a single curated list executed once at startup. Double-wrapping is not reachable through the intended API path.

Infrastructure (ValidatingCommandHandler, ValidationError → HTTP 400 mapping, DI wiring) is otherwise clean: build passes, 5 unit tests green, unwrapped handlers are unchanged.

---

## Code Review: 2026-12-17 01:55:00 - Features/Orders/CreateOrder + Features/Me/CreateMyOrder (Task 3.2)

- **Scope:** `Features/Orders/CreateOrder`, `Features/Me/CreateMyOrder`
- **Total Issues Found:** 2 (0 High, 0 Medium, 2 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-redundant-using) | `Features/Orders/CreateOrder/CreateOrderValidator.cs:1` | Low | Code Style & Logging | Redundant self-namespace using | Remove the using |
| [Issue 2](#issue-2-duplicated-window-predicate) | `Features/Me/CreateMyOrder/CreateMyOrderValidator.cs:17` | Low | Code Style & Logging | Window predicate duplicated across two validators | Documented; separate types, no shared interface |

### Detailed Findings

#### Issue 1: Redundant using
<a id="issue-1-redundant-using"></a>
- **Severity:** Low — Code Style & Logging. Removed the self-namespace `using`. Cosmetic.

#### Issue 2: Duplicated window predicate
<a id="issue-2-duplicated-window-predicate"></a>
- **Severity:** Low — Code Style & Logging. The "a pickup window was supplied" check exists in both validators. Left with a note: CreateOrderCommand and CreateMyOrderCommand are separate record types with no shared interface; a shared helper would need an awkward abstraction for two lines.

Validators correctly scope to INPUT SHAPE and do not duplicate domain business rules. Build passes; 22 unit/property + 5 integration tests green.

---

## Code Review: 2026-12-17 02:15:00 - Features/Me/CreateMyProfile (Task 3.3)

- **Scope:** `Features/Me/CreateMyProfile`
- **Total Issues Found:** 2 (0 High, 1 Medium, 1 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-when-cascaded) | `Features/Me/CreateMyProfile/CreateMyProfileValidator.cs:20` | Medium | Validation and Invariants | When() cascaded over the required check, so a blank phone was NOT rejected | Split required and format into two RuleFor chains |
| [Issue 2](#issue-2-helper-visibility) | `Features/Me/CreateMyProfile/CreateMyProfileValidator.cs:36` | Low | Code Style and Logging | Helper is internal but used only in-class | Left internal for test access |

### Detailed Findings

#### Issue 1: When cascaded over required check
<a id="issue-1-when-cascaded"></a>
- **Severity:** Medium, Validation and Invariants.
- **Short Problem:** A trailing When(non-blank) on a chain that began with the required check made the WHOLE chain skip for a blank value, so an empty or whitespace phone passed validation.
- **Short Fix:** Separate the always-on required rule from the conditional format rule into two RuleFor chains.
- **Context and Impact:** Caught by the blank-phone unit tests (they failed first, then passed after the fix). Exactly the silent validation hole the task set out to close. FIXED and re-tested.

#### Issue 2: Helper visibility
<a id="issue-2-helper-visibility"></a>
- **Severity:** Low, Code Style and Logging. The phone-format helper is internal static, used only inside the class. Kept internal so it stays reachable for focused unit testing; harmless.

NOTE: No settings validator was added. UpdateSettings already validates all-or-nothing in its handler and is covered by the existing SettingsValidatorPropertyTests; adding an edge validator would duplicate working business validation. Correct scope decision per the skill's "do not duplicate domain rules".
