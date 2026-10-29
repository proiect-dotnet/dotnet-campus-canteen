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
