# Campus Canteen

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
- **Evaluation:** trained on all but the last 14 days, then predicting those 14 days. On the reference series (seed 42, history ending 2026-10-31): **SSA MAE 5.93** vs **7.57** for the naive "same weekday last week" baseline. The check runs as a unit test (`SsaDemandForecasterTests`).
- **Menu-mix assumption for stock needs:** one order is one portion of one menu item, and orders are spread evenly over all menu items. Each ingredient's need is `ceil(predicted orders x count of that ingredient over all items / number of items)`, compared with the current stock. One warning is logged for every ingredient with a shortage.

```powershell
# Predicted orders per day (days: 1..14, default 7)
curl "http://localhost:5119/api/v1/forecast/orders?days=7"
# -> [{"date":"2026-11-01","predictedOrders":39},{"date":"2026-11-02","predictedOrders":140}, ...]

# Ingredient needs vs current stock
curl "http://localhost:5119/api/v1/forecast/stock-needs?days=7"
# -> {"days":7,"totalPredictedOrders":777,"menuItemCount":2,
#     "ingredients":[{"ingredient":"Potato","needed":777,"inStock":100,"shortage":677}, ...]}

# Invalid horizon -> 400 "Forecast horizon must be between 1 and 14 days | Provided Days: 20"
curl "http://localhost:5119/api/v1/forecast/orders?days=20"
```

If `stock-needs` (or `/api/v1/stocks`) returns `no such table: Stocks`, your local `campus_canteen.db` was created before the stock table existed. Delete it and restart so it is recreated with the seeded stock.
