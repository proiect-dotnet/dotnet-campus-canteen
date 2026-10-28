# PROMPTS.md

## Skill 1: cqrs

### 1. Writing cqrs v1
- **Asked:** write only the `cqrs` skill (no production code): Create/Update/Delete as commands, Get* as queries, one folder per use case, hand-written handlers behind small interfaces (no mediator), `Result` instead of exceptions for expected failures, endpoints only map the result to HTTP, matching the real conventions of the repo. Prompt summarized here; it also asked for rules, folder layout, an example and a checklist.
- **Skill that ran:** none (this step creates it).
- **Result:** `.claude/skills/cqrs/SKILL.md` v1, commit `1351b5c`.

### 2. First test: v1 on CreateMenuItem
- **Asked:** `/cqrs convert the CreateMenuItem slice to a CQRS command`
- **Skill that ran:** cqrs v1. **Generated:** commit `c3da870` (shared `Features/Common/*`, `HandlerExtensions.cs`, `CreateMenuItemCommand/Handler`, thin endpoint).
- **Checks:** build, checklist, runtime test (valid POST -> 201 + Location, invalid -> 400).
- **Problems found (skill gaps):**
    1. The skill's example had no `Ingredients`, while the real `CreateMenuItemRequest` has it, and no rule said to copy fields from the real request. (The agent noticed it by itself this time, but nothing in the skill required it.)
    2. Checklist item 6 was wrong: `find Features -name "*Handler.cs"` also matches `ICommandHandler.cs` and `IQueryHandler.cs`, so it printed 5 instead of 3.
    3. Failure log did not say why: `"Failed to create MenuItem ... due to validation error"` (rule 15 only said "keep the existing messages").

### 3. Skill improved: v2 (before -> after)
Commit `ac8eb8e` (also fixed a typo in the frontmatter first line, `e---`).

| Problem | Before | After |
|---|---|---|
| 1. Fields | A.4: "One parameter per ... body field the old handler used" | A.4 adds: "Copy ALL fields from the REAL current `<UseCase>Request`, not from the example"; the example is marked "shape only"; new checklist item 13 compares the command with the real Request |
| 2. Count check | `find Features -name "*Handler.cs" \| wc -l` | `find Features -name "*Handler.cs" -not -path "Features/Common/*" \| wc -l` must equal `grep -c "AddScoped" Features/HandlerExtensions.cs` |
| 3. Log | "Keep the existing messages" | Every failure log must include the error text with `{Message}` |

**Re-run with v2 (new session) on two other slices:**
- `/cqrs` convert GetMenuItemById to a query -> commit `fce1a0d`
- `/cqrs` convert UpdateMenuItem to a command -> commit `56ffa84`

**Evidence that v2 fixed the problems:**
- Checklist 6 now counts correctly: `handlers: 2 / AddScoped: 2` and `3 / 3` (v1 command gave 5).
- UpdateMenuItem: the real request has 6 properties (`Name, Description, Price, Currency, ImgUrl, Ingredients`); all 6 are in the generated command and passed to the domain.
- Logs now contain the reason, e.g. `Failed to update MenuItem ... due to validation error: Can't set MenuItem.Price to a negative price | Provided Price: -5 USD`.
- Runtime: GET existing 200, unknown 404; PUT valid 200 (GET shows new values), unknown 404, invalid 400 (GET shows the old values, state unchanged).

### 4. Next gaps found with GetMenuItems (basis for v3)
- **Asked:** `/cqrs` convert GetMenuItems to a query (it has a query-string parameter `onlyAvailable` and uses two repositories).
- **Result:** build and checklist passed, 200 on all valid calls; the agent had to improvise because the skill did not cover:
    1. query-string parameters (rules 5 and 18 only mention route and body);
    2. synchronous repository methods (`IStockRepository.GetStock`), while rule 11 says "await every repository call";
    3. outdated repo facts: the skill said all `InMemory*` classes were deleted, but `InMemoryStockRepository` exists (Singleton).
- **v3:** fix these three points and add a checklist item for query-string parameters. Commits `b504daf` (points 1-3, checklist 14) and `26ea0a8` (examples, checklist 3, inline validation). DeleteMenuItem (`497d370`) and UpdateMenuItemPrice (`a4a1a6b`) were generated with the first v3 commit.
- **Known remaining issues (at that time):** `CreateMenuItemHandler` (generated with v1) still logs without `{Message}`; the skill's own examples still omit `Ingredients`; no rule says which error code to use for validation written inline in an old endpoint. All three fixed by `26ea0a8` / Entry 5.

| Rule | Before (v2) | After (v3) |
|---|---|---|
| 5 | records carry "route values plus body values" | query-string values are copied too, same type, nullability and position (`GetMenuItemsQuery(bool? OnlyAvailable)`) |
| 18 | `Handle`: route values, Request, handler interface | query-string value stays a plain `Handle` parameter before the handler; drop `= null` if needed |
| 11 | "`await` every repository call" | `await` only methods returning `Task`; sync ones (`IStockRepository.GetStock`) called directly; any repo lifetime allowed |
| Repo facts | "all `Sqlite*`; InMemory classes were deleted"; repos Scoped | `InMemoryStockRepository` exists, Singleton; handlers Scoped; re-verify facts at every use |
| 14 | no rule for inline endpoint checks | inline check moves to the handler as `Error("Invalid<Thing>", same text)` -> 400 |
| 15 | `{Message}` on failure logs | also on not-found warnings (create `Error` first, log `error.Message`) |
| Examples | GetMenuItemById not-found log without `{Message}`; no `Ingredients` | log has `{Message}`; Create command/handler/endpoint and GetById response include `Ingredients` |
| Checklist 3 | greps all `*Endpoint.cs` repo-wide (fails while partly converted) | only endpoints in folders with a `*Command.cs`/`*Query.cs` (listed first) |
| Checklist 14 | (none) | every old query-string parameter is in the Query/Command and in `Handle`, same type |

### 5. Applying cqrs to the CRUD slices
- **Asked:** improve the skill to v3, then use `/cqrs` on the five CRUD use cases of MenuItem and DailyMenu, regenerating CreateMenuItem from its pre-conversion state as a before/after proof. Build, full checklist and a runtime smoke test (one success, one failure) per slice, commit per resource.
- **Scope decision:** only the CRUD slices of MenuItem and DailyMenu; GetDailyMenuByDate, Add/RemoveMenuItem(To/From)DailyMenu, the PATCH-style MenuItem updates, Students and Orders were intentionally not converted.
- **Skill that ran:** cqrs v3 (`26ea0a8`). Checklist: all items pass, `handlers: 11 / AddScoped: 11`.

| Resource | Slice | How | Success | Failure | Commit |
|---|---|---|---|---|---|
| MenuItem | Create | regenerated (A) | 201 + Location | 400 (negative price) | `d1e84dc` |
| MenuItem | GetById | already v2 | 200 | 404 | `fce1a0d` |
| MenuItem | GetAll | already v2 | 200 (also `?onlyAvailable=true`) | 400 (`?onlyAvailable=abc`, binding) | `6516fa6` |
| MenuItem | Update | already v2 | 200 | 400 (currency 99), 404 | `56ffa84` |
| MenuItem | Delete | already v3 | 204 | 404 | `497d370` |
| DailyMenu | Create | A | 201 + Location | 400 (past date) | `3c0aa02` |
| DailyMenu | GetById | new (B) | 200 | 404 | `3c0aa02` |
| DailyMenu | GetAll | A | 200 | none (no input can fail) | `3c0aa02` |
| DailyMenu | Update | A | 200 (`menuDate` and `date` alias) | 400 (past date), 404 | `3c0aa02` |
| DailyMenu | Delete | A | 204 | 404 | `3c0aa02` |

- **CreateMenuItem v1 -> v3 (same failing request, price -5):**
    - v1: `Failed to create MenuItem with Name {name} due to validation error`
    - v3: `Failed to create MenuItem with Name Bad due to validation error: Can't set MenuItem.Price to a negative price | Provided Price: -5 USD`
- **Accepted status differences:** duplicate 400 -> 409; `DatabaseError` on delete 404 -> 400; 404 bodies now carry the message. None other observed.
- **Skill gaps found in this phase:**
    1. Alias request properties (`UpdateDailyMenuRequest.Date` = `MenuDate`) with a ternary in the old endpoint: rule 19 forbids it in the endpoint, so both fields went into the command and the ternary into the handler. Rule 19 / A.4 should say this explicitly.
    2. A list query with no input has no failure case to smoke-test (GetDailyMenus); the checklist should say so instead of asking for one.
    3. Procedure B does not say where to map the new endpoint relative to existing ones, or to check for route conflicts (`/{id:guid}` vs `/date/{date}`).
    4. The skill loader showed an older snapshot of SKILL.md (broken checklist 3 command) right after the commit; the agent followed the file on disk.

Scope: CRUD slices of MenuItem and DailyMenu are generated as CQRS; extra slices (Student, Order, Ingredient, PATCH-style updates) are intentionally not converted. (Exception: UpdateMenuItemPrice, a PATCH, was already converted in `a4a1a6b` before this decision and was left as is.)

## Skill 2: efcore-sqlite-repositories

### 1. Writing efcore-sqlite-repositories v1
- **Asked:** write only the `efcore-sqlite-repositories` skill (no production code): replace in-memory repositories with EF Core + SQLite implementations of existing domain interfaces (`Domain/**/I*Repository.cs`) without altering domain contracts, vertical slices, or CQRS handlers. Include facts about the repo (single project, .NET 10, existing `AppDbContext`, file-scoped namespaces), rules for Fluent API mapping, value converters for enums and value objects, `Result`/`Error` error handling instead of uncaught exceptions, Scoped DI registration, folder layout, code examples, and a verification checklist.
- **Skill that ran:** none (this step creates it).
- **Result:** `.claude/skills/efcore-sqlite-repositories/SKILL.md` v1, commit `35a4be8` (`423087d`).

### 2. First test: v1 on Stocks and Ingredients
- **Asked:** `/efcore-sqlite-repositories` implement SQLite persistence for Stocks and Ingredients: map `StockItem` via Fluent API, register `DbSet<StockItem>` in `AppDbContext`, implement `SqliteStockRepository.cs` adhering to `IStockRepository`, update DI in `DatabaseExtensions.cs` to register it as Scoped, delete `InMemoryStockRepository.cs`, and generate isolated persistence tests (`SqliteStockRepositoryTests.cs`) under `Given_<state>_When_<action>_Then_<expected>`.
- **Skill that ran:** efcore-sqlite-repositories v1. **Generated:** commit `1e8c2ba` (`Infrastructure/StockItem.cs`, `Infrastructure/Configurations/StockItemConfiguration.cs`, `Infrastructure/SqliteStockRepository.cs`, deleted `InMemoryStockRepository.cs`, and created `tests/dotnet-campus-canteen.Tests/SqliteStockRepositoryTests.cs`).
- **Checks:** `dotnet build` succeeded, but `dotnet test` raised globbing conflicts and data seeding / concurrency issues during the initial run.
- **Problems found (skill gaps):**
  1. Synchronous interface vs. Async rule: `IStockRepository` contains purely synchronous methods (`int GetStock`, `void SetStock`, `bool TryDeductStock`), while v1 rules explicitly demanded `Task<Result>` and `await` on every operation.
  2. Test SDK globbing collision: the main project is Web SDK and automatically included test files via default globbing, breaking the test build.
  3. Missing initial seed data & thread-safety rules: no guidance on seeding default stock quantities via Fluent API (`HasData`) to match previous in-memory state, and no rule addressing thread safety (`lock`) for synchronous mutation calls.

### 3. Skill improved: v2 (before -> after)

| Problem | Before | After |
|---|---|---|
| 1. Synchronous repo methods | Rule 1 & 11: "All repository operations must be async (`Task<Result>`), await every call" | Added Rule 16: "Synchronous interfaces (e.g. `IStockRepository`) must implement synchronous EF Core operations faithfully; protect mutations via internal synchronization (`lock`)" |
| 2. Test isolation | No rule on test project exclusion | Added checklist & project rule: `<DefaultItemExcludes>` must exclude `tests/**` in the main `.csproj` to prevent globbing collisions |
| 3. Seed data & enum keys | Generic Fluent API mapping; no mention of default catalog stock | Entities without dedicated domain models use persistence models (`StockItem`) with `builder.HasData(...)` for all 12 ingredients and enum string conversions |

**Re-run with v2:**
- Re-executed generation and test suite setup targeting `SqliteStockRepository` and `StockItemConfiguration`.

**Evidence that v2 fixed the problems:**
- `SqliteStockRepository.cs` implements `IStockRepository` synchronously without changing any Domain interface or signature.
- `StockItemConfiguration.cs` seeds all 12 standard ingredients (`Potato`, `Bread`, `Ketchup`, `Mayo`, `Chicken`, `Cheese`, `Lettuce`, `Tomato`, `Bun`, `BeefPatty`, `Egg`, `Rice`) via `builder.HasData(...)`.
- `dotnet-campus-canteen.csproj` properly excludes `tests/**`, resolving SDK compilation collisions.
- 15/15 tests in `SqliteStockRepositoryTests.cs` pass against a real SQLite `:memory:` connection (0 failed, 0 skipped).
- Zero changes to `Domain/**` and `Features/**` (`git diff -- Domain Features` is completely empty).


## Final summary
- **Best improvement:** v1 -> v2 on the "copy all request fields" rule: with the example alone the agent had to guess; with the explicit rule plus a checklist item it listed the 6 real properties and passed all of them on.
- **Vague vs. specific:** v1 had a wrong check (count 5 instead of 3) and no instruction about log messages, so the output looked fine but the checks and logs were misleading; each specific rule removed one of those problems.
- **v3 evidence:** the regenerated CreateMenuItem differs from v1 only in the failure log, which now includes the reason; all 10 CRUD slices build, pass the checklist (11 handlers / 11 registrations) and return the expected 2xx/4xx codes at runtime; every handler failure log seen in the run includes the error text.
- **Still to improve:** the 4 gaps of Entry 5 (alias fields, no-failure queries, route placement in Procedure B, stale skill snapshot).
