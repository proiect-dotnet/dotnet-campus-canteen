using dotnet_campus_canteen.Features;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Students;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Infrastructure.Forecasting;
using dotnet_campus_canteen.Infrastructure.MenuSuggestions;
using dotnet_campus_canteen.Infrastructure.Notifications;
using dotnet_campus_canteen.Infrastructure.Messaging;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using dotnet_campus_canteen.Infrastructure.Payments;
using dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;
using dotnet_campus_canteen.Infrastructure.ReadyTimes;
using dotnet_campus_canteen.Infrastructure.Settings;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Runtime operational-settings overlay. A single SettingsReloadSignal is shared between the
// configuration provider (which re-reads the SQLite AppSettings table) and the DI container
// (the admin PUT handler triggers it after a save). Added LAST to the configuration so a stored
// override wins over the same key in appsettings.json; an absent key keeps the appsettings
// default. IOptionsSnapshot<T> consumers then re-bind the effective value per request, so a
// saved change takes effect without restarting the app.
var settingsReloadSignal = new SettingsReloadSignal();
((IConfigurationBuilder)builder.Configuration).Add(new SettingsStoreConfigurationSource(
  () => builder.Configuration["Settings:OverlayConnectionString"]
        ?? builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Data Source=campus_canteen.db",
  settingsReloadSignal));
builder.Services.AddSingleton(settingsReloadSignal);

// Keycloak settings reused for both JWT validation (AddKeycloakAuthentication) and
// the Swagger UI "Authorize" button below. The OAuth2 client id for Swagger login
// is the public OIDC client, which also happens to be the token audience.
var keycloakOptions = builder.Configuration.GetSection(KeycloakOptions.SectionName).Get<KeycloakOptions>()
                      ?? new KeycloakOptions();
const string swaggerOAuthClientId = "campus-canteen-api";

// Render, Heroku, and other container hosts provide a PORT environment variable.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
  builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
  // Only advertise the OAuth2 flow in Swagger when a Keycloak authority is configured
  // (local dev / any environment with the Keycloak section set). Without an authority
  // there is nothing to point the "Authorize" button at, so leave the doc untouched.
  if (string.IsNullOrWhiteSpace(keycloakOptions.Authority))
  {
    return;
  }

  // Derive the realm's OIDC endpoints from the Authority so the Swagger login points
  // at the same realm the API validates tokens against. Authority is the realm base,
  // e.g. http://localhost:8080/realms/campus-canteen.
  var authority = keycloakOptions.Authority.TrimEnd('/');
  var authorizationUrl = new Uri($"{authority}/protocol/openid-connect/auth");
  var tokenUrl = new Uri($"{authority}/protocol/openid-connect/token");

  const string schemeId = "keycloak";

  options.AddSecurityDefinition(schemeId, new OpenApiSecurityScheme
  {
    Type = SecuritySchemeType.OAuth2,
    Description = "Keycloak OAuth2 (Authorization Code + PKCE). Log in as a seed user " +
                 "(student1 / kitchen1) to call protected /api/v2 endpoints.",
    Flows = new OpenApiOAuthFlows
    {
      AuthorizationCode = new OpenApiOAuthFlow
      {
        AuthorizationUrl = authorizationUrl,
        TokenUrl = tokenUrl,
        Scopes = new Dictionary<string, string>
        {
          ["openid"] = "OpenID Connect scope",
          ["profile"] = "User profile",
        },
      },
    },
  });

  options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
  {
    {
      new OpenApiSecuritySchemeReference(schemeId, document, externalResource: null),
      new List<string> { "openid", "profile" }
    },
  });
});

builder.Services.InitDatabaseConnections(builder.Configuration);
builder.Services.AddKeycloakAuthentication(builder.Configuration);
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.Configure<PickupWindowOptions>(builder.Configuration.GetSection(PickupWindowOptions.SectionName));
builder.Services.Configure<OrdersOptions>(builder.Configuration.GetSection(OrdersOptions.SectionName));
builder.Services.Configure<dotnet_campus_canteen.Infrastructure.Time.CanteenClockOptions>(builder.Configuration.GetSection(dotnet_campus_canteen.Infrastructure.Time.CanteenClockOptions.SectionName));
builder.Services.Configure<dotnet_campus_canteen.Features.Loyalty.LoyaltyRewardsOptions>(builder.Configuration.GetSection(dotnet_campus_canteen.Features.Loyalty.LoyaltyRewardsOptions.SectionName));
builder.Services.Configure<NoShowPenaltyOptions>(builder.Configuration.GetSection(NoShowPenaltyOptions.SectionName));
builder.Services.Configure<DataSeedingOptions>(builder.Configuration.GetSection(DataSeedingOptions.SectionName));
// Runtime int[] overrides for DataSeeding are applied as a post-configure step (the config binder
// cannot cleanly replace a differently-sized array through layering). See DataSeedingOverlayPostConfigure.
builder.Services.AddSingleton<Microsoft.Extensions.Options.IPostConfigureOptions<DataSeedingOptions>, dotnet_campus_canteen.Infrastructure.Settings.DataSeedingOverlayPostConfigure>();
builder.Services.AddFeatureHandlers();
builder.Services.AddForecasting();
builder.Services.Configure<ReadyTimeOptions>(builder.Configuration.GetSection(ReadyTimeOptions.SectionName));
builder.Services.AddReadyTimeEstimation();
builder.Services.AddDailyMenuSuggestions();
builder.Services.AddOrderNotifications(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddExchangeRates(builder.Configuration);
builder.Services.AddPayments(builder.Configuration);
builder.Services.AddHostedService<AlmostReadyBackgroundService>();
// Outbox relay + order-event consumer. Both self-disable via Outbox/RabbitMq options
// (they no-op in Testing), so registering them unconditionally is safe.
builder.Services.AddHostedService<OutboxRelayBackgroundService>();
builder.Services.AddHostedService<OrderEventConsumerBackgroundService>();
// Prunes processed outbox rows older than Outbox:RetentionHours. Self-disables via
// Outbox:RetentionEnabled (off in Testing), so unconditional registration is safe.
builder.Services.AddHostedService<OutboxRetentionBackgroundService>();
// Daily RON->EUR rate poller. Self-disables via ExchangeRate:RefreshEnabled (off in
// Testing), so it makes no outbound HTTP call there; registering it unconditionally is safe.
builder.Services.AddHostedService<ExchangeRateRefreshBackgroundService>();

// CORS for the local Vite dev server (http://localhost:5173) so the browser can connect the
// SignalR hubs DIRECTLY to the backend (http://localhost:5119) instead of through Vite's dev
// proxy, whose WebSocket upgrade for /hubs is unreliable ("stopped during negotiation").
// AllowCredentials is required for SignalR. The allowed origins are dev-only; configure
// "Cors:AllowedOrigins" to override.
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
  ?? new[] { "http://localhost:5173", "http://127.0.0.1:5173" };
builder.Services.AddCors(options =>
{
  options.AddPolicy("web", policy => policy
    .WithOrigins(corsOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials());
});

var app = builder.Build();

app.UseExceptionHandler();

await app.InitializeDatabaseAsync(args);

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("EnableSwagger", true))
{
  app.UseSwagger();
  app.UseSwaggerUI(options =>
  {
    // Public client (no secret): PKCE replaces the client secret for the browser flow.
    options.OAuthClientId(swaggerOAuthClientId);
    options.OAuthAppName("Campus Canteen API — Swagger");
    options.OAuthUsePkce();
    options.OAuthScopes("openid", "profile");
  });
}

app.MapGet("/", () => Results.Redirect("/swagger"));

app.UseCors("web");

app.UseAuthentication();
app.UseAuthorization();

// After authentication so the user's `sub` claim is available for per-user
// partitioning. Only /api/v2 paths are throttled (see RateLimitingExtensions).
app.UseRateLimiter();

app.MapEndpoints();

app.MapHub<OrderStatusHub>("/hubs/orders");

app.Run();

public partial class Program {}
