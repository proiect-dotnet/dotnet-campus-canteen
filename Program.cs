using dotnet_campus_canteen.Features;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Forecasting;
using dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;
using dotnet_campus_canteen.Infrastructure.ReadyTimes;

var builder = WebApplication.CreateBuilder(args);

// Render, Heroku, and other container hosts provide a PORT environment variable.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
  builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.InitDatabaseConnections(builder.Configuration);
builder.Services.Configure<PickupWindowOptions>(builder.Configuration.GetSection(PickupWindowOptions.SectionName));
builder.Services.AddFeatureHandlers();
builder.Services.AddForecasting();
builder.Services.Configure<ReadyTimeOptions>(builder.Configuration.GetSection(ReadyTimeOptions.SectionName));
builder.Services.AddReadyTimeEstimation();
builder.Services.AddHostedService<AlmostReadyBackgroundService>();

var app = builder.Build();

await app.InitializeDatabaseAsync(args);

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("EnableSwagger", true))
{
  app.UseSwagger();
  app.UseSwaggerUI();
}

app.MapGet("/", () => Results.Redirect("/swagger"));

app.MapEndpoints();

app.Run();

public partial class Program {}
