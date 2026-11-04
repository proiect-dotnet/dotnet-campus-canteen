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


