# Campus Canteen

API Runs on:
https://dotnet-campus-canteen.onrender.com

## Functionalities

### Student Functionalities

- Student can view the daily menu
- A Student can order food ( He can also cancel it)
  - A student can't cancel an order after `10:00AM`
- Student can choose pickup window 
  - Each 15min pickup window accepts at most N order
- Student can check order status
- Orders close at `10:00AM`
- If 2 Students order the last portion at the same time, only one gets the order, the other gets rejected
- If order does not get picked up, it gets marked as `NoShow` (+ Student penalty?)

```
*Order Statuses*
+--Preparing
|
+--Done / Ready for pickup
      +               +
      |               |
      +               +
   Picked Up       No Show
```

### Kitchen Staff Functionalities

- Creates / Publishes / Updates daily menu
- View order / Update order status
- View daily reports / statistics
- View demand forecast
- View / Update current stocks

## Modules

 1. Data Base Modelling
 2. Kitchen Staff Backend Logic
 3. Student Backend Logic
 4. AI / ML / Demand Forecasting
 5. Testing
 6. Frontend

## Basic Flow Diagram (Claudiu has been used)

![Diagram](https://myimgs.org/storage/images/58464/Screenshot2026-10-13220746.png)

## Authentication

Authentication is provided by a local **Keycloak** instance (OpenID Connect) and applies
to the **`/api/v2/...`** surface only. The full run instructions — starting Keycloak,
logging in from Swagger, and fetching tokens — live in [`HOWTORUN.md`](HOWTORUN.md); this
section describes the model.

- **Identity provider:** Keycloak at `http://localhost:8080`, realm `campus-canteen`,
  imported from `keycloak/import/campus-canteen-realm.json` (`docker compose up -d`).
- **Public OIDC client:** `campus-canteen-api` (Authorization Code + PKCE for Swagger
  login, Direct Access Grants for `curl`; no client secret).
- **Tokens:** `iss = http://localhost:8080/realms/campus-canteen`,
  `aud = campus-canteen-api`, realm roles in `realm_access.roles`.
- **Seed users (dev-only):** `student1` / `student1` (role `student`),
  `kitchen1` / `kitchen1` (role `kitchen-staff`).

### What each route surface requires

| Route surface | Requirement |
|---|---|
| `/api/v1/*`, `/student`, `/kitchen` (legacy v1) | **Anonymous** — no token, unchanged. |
| `/api/v2/student/...` (account + orders) | Valid token **with the `student` role**. |
| `/api/v2/student/menuitem`, `/api/v2/student/dailymenus` (read-only browse) | **Any authenticated** user (any role). |
| `/api/v2/kitchen/orders/...` (incl. order-status changes: confirm / ready / picked-up / no-show), `/api/v2/kitchen` menu & daily **writes**, `/stocks`, `/forecast` | Valid token **with the `kitchen-staff` role**. |
| `/api/v2/kitchen/menuitem`, `/api/v2/kitchen/dailymenus` **read-only browse** (`GET`) | **Any authenticated** user (any role) — a logged-in student can browse but not write. |

Every `/api/v2/...` request without a valid token gets **401**; a valid token lacking the
required role gets **403**. v1 enforces nothing and is the legacy surface.

### Logging in

Two ways to obtain a token (both detailed in `HOWTORUN.md`):

1. **Swagger "Authorize" button** — the OpenAPI document now advertises the Keycloak
   OAuth2 scheme, so Swagger UI shows an **Authorize** button and a lock on protected
   operations. Click it, log in as `student1` or `kitchen1`, and Swagger sends the bearer
   token automatically. The client id `campus-canteen-api` is prefilled, PKCE is enabled,
   and no secret is needed.
2. **`curl` password grant** — scriptable token fetch for the same seed users.

### Note for a frontend / generated client

The OpenAPI document (`/swagger/v1/swagger.json`) now advertises the `keycloak` OAuth2
security scheme and a security requirement on the operations. A generated client (NSwag,
`openapi-typescript`, etc.) must obtain a Keycloak token and send
`Authorization: Bearer <token>` on every `/api/v2/...` request; v1 routes need no header.
No frontend exists in this repo yet — this is guidance only.


## Real-time order notifications (outbox + RabbitMQ)

Order status changes are delivered to the owning student in real time over SignalR, and
delivery is **durable**: the event is written to a transactional **outbox** table in the same
transaction as the status change, a background **relay** publishes it to a RabbitMQ topic
exchange (`order.events`), and a background **consumer** reads the durable queue and pushes
it to the student's SignalR group on the hub `/hubs/orders`.

```
status transition ─(same tx)→ outbox row → relay → RabbitMQ (order.events) → consumer → SignalR → student
```

- **At-least-once, idempotent:** a crash or broker redelivery can re-send an event; each
  payload is the full current status, so a duplicate push is harmless on the client.
- **Dead-lettering:** after `Outbox:MaxAttempts` failed publishes a row is marked processed
  (not retried forever), with the last error kept for diagnostics.
- **Retention:** a background sweep prunes processed rows older than `Outbox:RetentionHours`.
- **Off by default:** the broker hop is `RabbitMq:Enabled=false` by default and fully disabled
  in the test environment, so the app and tests run with no broker — transitions still persist
  their outbox rows durably and wait for the relay to be enabled.

The architecture, the `RabbitMq`/`Outbox` config keys, the management UI, how to run it
locally, the observability (structured logs + `CampusCanteen.Outbox` metrics), and the
command for the broker-gated end-to-end test are documented in
[`HOWTORUN.md`](HOWTORUN.md#real-time-order-notifications-outbox--rabbitmq).


## Running Tests

Run these commands from the repository root.

```powershell
# Run unit tests only
dotnet test .\dotnet-campus-canteen.UnitTests\dotnet-campus-canteen.UnitTests.csproj

# Run integration tests only
dotnet test .\dotnet-campus-canteen.IntegrationTests\dotnet-campus-canteen.IntegrationTests.csproj

# Run all tests
dotnet test .\dotnet-campus-canteen.slnx

# Run unit tests with coverage
dotnet test .\dotnet-campus-canteen.UnitTests\dotnet-campus-canteen.UnitTests.csproj --collect:"XPlat Code Coverage"

# Generate the HTML coverage report
reportgenerator `
  -reports:".\dotnet-campus-canteen.UnitTests\TestResults\*\coverage.cobertura.xml;.\dotnet-campus-canteen.IntegrationTests\TestResults\*\coverage.cobertura.xml" `
  -targetdir:".\coveragereport" `
  -reporttypes:Html
```

Open `.\coveragereport\summary.html` to view the coverage report.

## Forecasting

The kitchen can see a demand forecast for the next days and the ingredient stock it will need.

- **Model:** ML.NET Singular Spectrum Analysis (`ForecastBySsa`, package `Microsoft.ML.TimeSeries`) in `Infrastructure/Forecasting/SsaDemandForecaster.cs`, behind the `IDemandForecaster` port in `Domain/Forecasting`. Parameters: `windowSize = 28` (four weekly cycles), `seriesLength = 56`, automatic rank; negative predictions are clamped to 0.
- **The data is synthetic:** there is no real order history yet, so `SyntheticOrderHistoryGenerator` produces 120 days of daily order counts ending today, with a weekly pattern (weekdays ~100-125, weekend ~20-35), a slight upward trend (+0.15 orders/day) and Gaussian noise from a fixed seed (42). Replace `SyntheticOrderHistoryProvider` with a provider based on real orders once enough exist.
- **Per-product forecast:** one SSA model per menu item, on that item's own series. The synthetic product series are the daily total split between the products (`GenerateByMenuItem`), so the products always add up to the total. Patterns, in `Id` order: Friday peak, slow upward trend, flat. There is no real per-product history yet.
- **Confidence interval:** 95% bounds from `ForecastBySsa`, clamped at 0. In a backtest on the synthetic data (14 held-out days, 28 end dates) they contained the real value 91.8% of the time for products and 78.6% for the total, so they are narrower than the nominal 95%.
- **Evaluation:** trained on all but the last 14 days, then predicting those 14 days. On the reference series (seed 42, history ending 2026-10-31): **SSA MAE 5.93** vs **7.57** for the naive "same weekday last week" baseline. The total runs as a unit test (`SsaDemandForecasterTests`), every product through `IMenuItemDemandForecaster.Evaluate` (`MenuItemDemandForecasterTests`), and all numbers are logged with a `beatsBaseline` flag whenever the models are fitted. Averaged over 28 end dates and 14 products: product MAE 1.13 vs 1.38 baseline, with the model winning 70% of the time.
- **A product whose model does not beat its baseline uses the baseline** (`method: "baseline"`), and so does a cold start: fewer than 71 days of history, that is 57 for `trainSize > 2 x windowSize` plus 14 held out. The baseline is "same weekday last week", or the product's average with less than a week of history. The winner can change with the end date, because the data ends today.
- **Stock needs:** one portion of a product uses its ingredient list once. Each ingredient's need is `ceil(sum over products of predicted portions x uses of that ingredient in the product)`, compared with the current stock, which is only read. One warning is logged for every ingredient with a shortage.

```powershell
# Predicted orders per day (days: 1..14, default 7)
curl "http://localhost:5119/api/v1/forecast/orders?days=7"
# -> [{"date":"2026-11-01","predictedOrders":39,"lowerBound":27,"upperBound":51}, ...]

# Predicted portions per menu item (add &menuItemId=<id> for one product; unknown id -> 404)
curl "http://localhost:5119/api/v1/forecast/menuitems?days=7"
# -> [{"menuItemId":"...","name":"...","method":"ssa","forecast":[{"date":"2026-11-05","predictedPortions":12,"lowerBound":9,"upperBound":15}, ...]}, ...]

# Ingredient needs vs current stock
curl "http://localhost:5119/api/v1/forecast/stock-needs?days=7"
# -> {"days":7,"totalPredictedOrders":777,"menuItemCount":2,
#     "ingredients":[{"ingredient":"Potato","needed":777,"inStock":100,"shortage":677}, ...]}

# Invalid horizon -> 400 "Forecast horizon must be between 1 and 14 days | Provided Days: 20"
curl "http://localhost:5119/api/v1/forecast/orders?days=20"
```

If `stock-needs` (or `/api/v1/stocks`) returns `no such table: Stocks`, your local `campus_canteen.db` was created before the stock table existed. Delete it and restart so it is recreated with the seeded stock.

## Order lifecycle and ready-time estimate (ML)

`Placed` (received) -> `Cooking` (confirmed by the kitchen) -> `AlmostReady` (automatic) -> `Ready` (kitchen only) -> `PickedUp` / `NoShow`, plus `Cancelled`.

| Transition | Who / endpoint |
|---|---|
| Placed -> Cooking + estimated interval | kitchen: `POST /api/v1/kitchen/orders/{id}/confirm` |
| Cooking -> AlmostReady | automatic only: background check every `ReadyTime:BackgroundCheckIntervalSeconds`, or by hand `POST /api/v1/kitchen/orders/almost-ready/check` |
| Cooking / AlmostReady -> Ready | kitchen: `POST /api/v1/kitchen/orders/{id}/ready` (the automatic rule never sets Ready) |
| AlmostReady / Ready -> PickedUp | `POST /api/v1/kitchen/orders/{id}/picked-up` (also allowed from Placed/Cooking, as before) |
| Ready -> NoShow | `POST /api/v1/kitchen/orders/{id}/no-show` (also allowed from Placed/Cooking, as before) |
| Placed -> Cancelled | student: `POST /api/v1/student/orders/{id}/cancel` (only before the kitchen confirms) |
| read status + interval | `GET /api/v1/orders/{id}/ready-time` (also under `/student/orders` and `/kitchen/orders`) |

- **Model:** ML.NET SDCA linear regression (`Infrastructure/ReadyTimes/SdcaReadyTimeEstimator.cs`) behind the `IReadyTimeEstimator` port (`Domain/ReadyTimes`). Features: portions, ingredients to prepare, orders already cooking, hour of day (+ rush-hour flag 12:00-13:59). Label: preparation minutes.
- **The data is synthetic:** no real preparation times exist yet. `SyntheticPreparationTimeGenerator` creates 2000 samples with a fixed seed (42). The last 20% are held out: **model MAE 1.19 min** vs **5.47 min** for the global-average baseline. The interval is `prediction +/- held-out MAE`.
- **Almost-ready rule:** a `Cooking` order becomes `AlmostReady` when `now >= estimatedReadyFrom - ReadyTime:AlmostReadyThresholdMinutes` (default 3). The background check is disabled in the `Testing` environment (`appsettings.Testing.json`).
- **No authentication exists:** "kitchen only" means "only mapped under `/kitchen`"; nothing stops a caller from using those routes.
- Enums are sent and returned as **numbers** in JSON (for example `status` `6` = `AlmostReady`).

This feature added three columns to `Orders` (`ConfirmedAt`, `EstimatedReadyFrom`, `EstimatedReadyTo`). The app does not migrate an existing database file, so an old `campus_canteen.db` fails with `no such column: o.ConfirmedAt`. Delete or rename it (or run with `--recreate-db`).


## Daily menu suggestion (ML-assisted)

`GET /api/v1/kitchen/dailymenus/suggestion?date=YYYY-MM-DD&size=N` (also under `/kitchen/dailymenus/suggestion`) suggests N menu items for a date. It only **suggests**: it never creates or changes a `DailyMenu` and never changes the stock; the cook decides.

- **Score:** no new model. Each item's score is its existing per-product forecast (`IMenuItemDemandForecaster`: SSA, or the baseline when SSA did not beat it) for the target date, so `date` must be between tomorrow and 14 days ahead (default: tomorrow). `size` is 1..20 (default 5). Invalid values return 400.
- **Rules** (`Domain/MenuSuggestions/DailyMenuSelector.cs`): items are taken by predicted portions (ties by name); an item is skipped when the stock left after the items already chosen does not cover its predicted portions (a local copy of the stock is used); items on the previous day's menu come after all the others (variety); if every chosen item is slower than the median dish (ready-time estimator, one portion at 12:00, empty queue), the last one is swapped for the best quick item that fits.
- **Response:** `{"date":"2026-11-12","size":3,"items":[{"menuItemId":"...","name":"Classic French Fries","predictedPortions":68,"reason":"high predicted demand"}, ...]}`. Fewer than N items come back when the stock does not cover more.
- **Evaluation (synthetic data, seed 42):** on 14 held-out days, the share of the day's real top-N sellers that the ranking also put in its top N. Reference series (14 products, history ending 2026-10-31, top 5): **model 94.3%**, same weekday last week 87.1%, most sold 77.1%. Averaged over 28 end dates: top 5 93.3% vs 90.6% / 78.0% (model wins on 20 of 28 dates); top 3 83.3% vs 78.9% / 82.0%; **top 7 82.9% vs 83.8% / 80.8% (the model loses to "same weekday last week")**. The numbers are logged on every call (`beatsBaselines`). Stock and variety rules are not part of this score, because past sales do not depend on them.
- **Limits:** all sales history is synthetic and assumes every item is offered every day, so "days since the item was last on a menu" carries no signal and was not used; prices and ingredient counts are not demand features either. Replace `SyntheticOrderHistoryProvider` with real order history before trusting the numbers.
