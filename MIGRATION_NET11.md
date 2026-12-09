# Campus Canteen — .NET 11 migration, real-time notifications, and ML resilience

This report documents three changes delivered together:

1. **Real-time order status notifications** over SignalR/WebSockets (Part A).
2. **ML resilience fallback** so the app keeps working when ML.NET cannot run natively (Part B).
3. **Migration from .NET 10 to .NET 11** across all four projects, Docker, and CI (Part C).

The work was done in that order deliberately: the two feature efforts (A and B) are pure C# behind existing abstractions and carry no framework risk, so they landed and went green on the current .NET 10 base first; the migration then moved a complete, tested codebase, letting any .NET 11 fallout surface once at the end.

Every task was followed by a scoped code review (recorded in `REVIEW.md`) and a prompt log (`PROMPTS.md`).

---

## Part A — Real-time order status notifications (SignalR)

### What it does

Students previously learned an order's progress only by polling `GET .../status` or `.../ready-time`. Now every status transition is pushed to the owning student in real time over a SignalR hub, with the pull endpoints retained as a fallback.

The seven transition points all notify after the change is **persisted**: `ConfirmOrder` (→ Cooking), `MarkOrderReady` (→ Ready), `MarkOrderPickedUp` (→ PickedUp), `MarkOrderNoShow` (→ NoShow), `CancelOrder` (→ Cancelled), and the two bulk/background handlers `MarkAlmostReadyOrders` (→ AlmostReady) and `ProcessExpiredOrders` (→ NoShow).

### How it works

- **Port:** `IOrderStatusNotifier` (`Features/Orders/Notifications/`) with a single `NotifyStatusChangedAsync(OrderStatusChangedNotification)`. Handlers depend only on this port, so the domain stays pure and unit tests inject a fake.
- **Payload:** `OrderStatusChangedNotification` (OrderId, StudentId, Status, EstimatedReadyFrom/To, OccurredAt), built with a `From(order, occurredAt)` factory.
- **Safe call site:** `OrderStatusNotifierExtensions.NotifyStatusChangedSafelyAsync` builds the notification and calls the notifier inside a log-and-swallow try/catch. A notification failure never fails an already-committed transition. Every handler notifies only after a successful `UpdateAsync` (for `CancelOrder`, after the transactional persistence result succeeds).
- **Transport:** `OrderStatusHub` (`Infrastructure/Notifications/`) at `/hubs/orders`, `[Authorize(Policy = Authenticated)]`. On connect, the caller's subject (`sub` / `NameIdentifier`) is resolved and the connection joins group `student:{sub}`. The hub is push-only (no server-callable methods).
- **Notifier implementation:** `SignalROrderStatusNotifier` sends the `OrderStatusChanged` event to group `student:{StudentId}` via `IHubContext<OrderStatusHub>`. Group naming, the method name, and subject resolution are centralized in `OrderNotificationGroups` so the join side (hub) and send side (notifier) cannot drift.
- **WebSocket auth:** SignalR WebSocket connections cannot send an `Authorization` header, so the JWT bearer options read the token from the `access_token` query string **only** for requests to `/hubs/orders`; all other requests keep using the header exclusively. The token is still fully validated (issuer, audience, lifetime).
- **Activation / config:** `AddOrderNotifications` registers SignalR and, when `Notifications:Enabled` (default `true`), replaces the default no-op notifier (`NoOpOrderStatusNotifier`, registered by `AddFeatureHandlers`) with the SignalR one. Setting `Notifications:Enabled = false` keeps the no-op (nothing is pushed; the hub is still mapped harmlessly).

### Client contract

- **Hub URL:** `/hubs/orders`
- **Auth:** bearer token via the `access_token` query string (e.g. `/hubs/orders?access_token=...`) for WebSocket connections; any authenticated user may connect.
- **Event:** `OrderStatusChanged` with the `OrderStatusChangedNotification` payload above.
- **Scope:** a client receives only its own student's events (group `student:{sub}`).

---

## Part B — ML resilience fallback

### Problem

All three ML features (demand forecasting, ready-time estimation, menu suggestion) call ML.NET. On some platforms the native libraries fail — on this arm64 macOS host the SSA time-series path throws from `Microsoft.ML.Transforms.TimeSeries.FftUtils` (MKL/OpenMP). Before this change, an SSA failure surfaced as HTTP 500 on the forecast/suggestion endpoints, and the ready-time estimator trained in its constructor, so a failure there could break DI/startup and `ConfirmOrder`.

### Decisions

- **Trigger:** runtime failure only (try/catch). No config switch.
- **Ready-time heuristic:** a transparent linear formula (no ML).
- **Visibility:** log-only. Response shapes are unchanged; the demand `method` field (`ssa`/`baseline`) keeps its existing accuracy-based meaning on the happy path.

### How it works

- **Heuristic ready-time estimator** (`HeuristicReadyTimeEstimator`): `3.0 + 1.2·items + 0.5·ingredients + 0.9·queue + (rush ? 3.0 : 0)`, floored at 1 minute, with a fixed ±1.5-minute interval. Coefficients mirror `SyntheticPreparationTimeGenerator` (the data the SDCA model trains on) so fallback estimates land on the same scale; it reuses that generator's `IsRushHour` so the two cannot diverge. No native code, no training, never throws for valid input.
- **Resilient ready-time estimator** (`ResilientReadyTimeEstimator`): builds the SDCA estimator **lazily** (SDCA trains in its constructor, which is where a native failure occurs); on any exception from construction or `Estimate`, logs once and permanently delegates to the heuristic. Registered in `AddReadyTimeEstimation` so DI/startup can never fail on ML native libraries.
- **Resilient demand forecaster** (`ResilientDemandForecaster`): wraps `SsaDemandForecaster`; on an ML exception in `Forecast`/`ForecastWithInterval`, logs once and returns `BaselineForecaster` output ("same weekday last week"). Transparent on the happy path, so the existing SSA-vs-baseline accuracy selection in `MenuItemDemandForecaster` is preserved. Both the total-order forecast and the per-product forecasts (and, transitively, the daily-menu-suggestion endpoint, which consumes `IMenuItemDemandForecaster`) inherit the fallback. Unlike the ready-time decorator it retries the inner forecaster each call, because SSA fits per call and a transient failure could recover.

### Observed effect on this host

The raw `SsaDemandForecasterTests` fail here with the native `FftUtils` error, yet all forecasting **integration** tests pass and `/api/v1/forecast/*` return 200 with baseline data — the application degrades gracefully instead of returning 500.

---

## Part C — .NET 10 → .NET 11 migration

### Scope and policy

All four projects moved from `net10.0` to `net11.0`. Package policy: bump the framework-coupled `Microsoft.*` packages to their 11.x line; hold everything else unless restore forces a change; preserve the license pin on FluentAssertions.

### SDK pin

Added `global.json` pinning the SDK to `11.0.100` with `rollForward: latestMinor` — explicit and reproducible, while still accepting future 11.x patch/minor SDKs.

```json
{ "sdk": { "version": "11.0.100", "rollForward": "latestMinor" } }
```

### Package changes (before → after) and reasoning

| Project | Package | Before | After | Reason |
|---|---|---|---|---|
| web | TargetFramework | net10.0 | net11.0 | migration target |
| web | Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.14 | 11.0.0 | framework-coupled |
| web | Microsoft.EntityFrameworkCore.Design | 10.0.14 | 11.0.0 | framework-coupled (kept equal to Sqlite) |
| web | Microsoft.EntityFrameworkCore.Sqlite | 10.0.14 | 11.0.0 | framework-coupled (kept equal to Design) |
| web | Swashbuckle.AspNetCore | 10.3.0 | 10.3.0 (held) | not runtime-coupled; restore did not require a bump |
| web | Microsoft.ML.TimeSeries | 5.0.1 | 5.0.1 (held) | not runtime-coupled; restore did not require a bump |
| UnitTests | TargetFramework | net10.0 | net11.0 | migration target |
| IntegrationTests | TargetFramework | net10.0 | net11.0 | migration target |
| IntegrationTests | Microsoft.AspNetCore.Mvc.Testing | 10.0.0 | 11.0.0 | framework-coupled |
| IntegrationTests | Microsoft.AspNetCore.SignalR.Client | 10.0.14 | 11.0.0 | framework-coupled (added in Part A; 10.0.0 carries advisory GHSA-334f-vvp4-7g6p, so never used) |
| IntegrationTests | Microsoft.EntityFrameworkCore.Sqlite | 10.0.14 | 11.0.0 | must match production EF version |
| tests/ | TargetFramework | net10.0 | net11.0 | migration target |
| tests/ | Microsoft.EntityFrameworkCore.Sqlite | 10.0.14 | 11.0.0 | must match production EF version |
| all test projects | FluentAssertions | 7.2.0 | 7.2.0 (held) | Apache 2.0 license requirement (7.*) |
| all test projects | xUnit / xunit.runner.visualstudio / Microsoft.NET.Test.Sdk / coverlet | unchanged | unchanged | restore did not require a bump |

At migration time, `11.0.0` was the only stable 11.x published for every framework-coupled package.

### Docker and CI

- `Dockerfile`: build stage `mcr.microsoft.com/dotnet/sdk:10.0 → 11.0`; runtime stage `mcr.microsoft.com/dotnet/aspnet:10.0 → 11.0`. Both tags verified to exist on MCR.
- `.github/workflows/ci.yml`: `dotnet-version: '10.0.x' → '11.0.x'`. The `libomp`/MKL step is unchanged — it provisions the OS-level OpenMP library ML.NET needs on the Linux runner and is independent of the .NET version (and is why the SSA tests that fail on arm64 macOS pass on CI).

### .NET 11 / EF Core 11 / ML.NET behavior differences

No .NET 11 or EF Core 11 behavioral regressions were found. Running the full matrix surfaced exactly one non-ML failure — the daily-menu-suggestion endpoint returning 404 — which was traced to a **pre-existing** bug (confirmed at git HEAD, unrelated to the migration): `GetDailyMenuSuggestionEndpoint.Map` had never been registered, so `/dailymenus/suggestion` fell through to the `/{id:guid}` route. It was fixed by registering the endpoint on the authenticated daily-menu browse group in `KitchenEndpoints`, matching the documented route policy.

---

## Verification checklist (on net11.0)

- **Build:** `dotnet build dotnet-campus-canteen.slnx -c Release` — 0 warnings, 0 errors across all four projects.
- **Unit tests:** 340/340 pass excluding the three raw-SSA ML classes. The 24 remaining failures are exclusively the raw SSA/`FftUtils` native limitation on arm64 macOS; they pass on CI (Linux + libomp).
- **Integration tests:** 221/221 pass — the forecast/suggestion endpoints work through the baseline fallback despite SSA failing natively here.
- **`tests/` project:** 4/4 pass.
- **Coverage:** `--collect:"XPlat Code Coverage"` produces cobertura XML and `reportgenerator` builds the HTML report on net11.
- **Part A live:** a connected student receives one `OrderStatusChanged` per transition (Cooking → Ready → PickedUp) in order; a different student receives nothing; anonymous hub connections are refused.
- **Part B live:** `/api/v1/forecast/orders` returns 200 with baseline data on this host where SSA cannot run.
- **net11 app boot:** the framework-dependent publish (`dotnet publish -c Release /p:UseAppHost=false`, the Dockerfile's build step) runs and boots on the net11 runtime, honors `PORT`, redirects `/` → `/swagger` (302), and serves `/swagger/index.html` (200).

### Open item

A live `docker build .` was **not** executed because the Docker daemon was unavailable on the migration host. The container's substantive steps (the exact publish command and running the published DLL on the net11 runtime) were validated locally; the image-layer assembly itself should be confirmed with `docker build` once a daemon is available. CI will also exercise it.
