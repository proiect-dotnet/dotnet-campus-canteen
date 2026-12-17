using System.Security.Claims;
using System.Threading.RateLimiting;
using dotnet_campus_canteen.Infrastructure.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure;

/// <summary>
/// Fixed-window rate limiting for the authenticated <c>/api/v2</c> surface.
/// Requests are partitioned per user (token <c>sub</c> / NameIdentifier), so one
/// noisy client cannot starve others, and an over-limit caller gets <c>429</c>.
/// Only <c>/api/v2</c> paths are limited; the anonymous v1 surface is untouched.
/// </summary>
public static class RateLimitingExtensions
{
  /// <summary>Policy name applied to the limiter's rejection and partitioning.</summary>
  public const string PerUserV2Policy = "per-user-v2";

  public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
  {
    services.Configure<RateLimitingOptions>(configuration.GetSection(RateLimitingOptions.SectionName));

    services.AddRateLimiter(limiter =>
    {
      limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

      // Add a Retry-After header so a well-behaved client knows when to retry.
      limiter.OnRejected = (context, cancellationToken) =>
      {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
          context.HttpContext.Response.Headers.RetryAfter =
            ((int)retryAfter.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return ValueTask.CompletedTask;
      };

      // Global partitioner: throttle ONLY the /api/v2 surface. Everything else
      // (v1, Swagger, SignalR hubs, health) returns a no-op limiter and is never
      // throttled. Options are read once at startup via IOptions.
      var options = configuration.GetSection(RateLimitingOptions.SectionName).Get<RateLimitingOptions>()
                    ?? new RateLimitingOptions();

      limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
      {
        var path = httpContext.Request.Path;
        if (!options.Enabled || !path.StartsWithSegments("/api/v2", StringComparison.OrdinalIgnoreCase))
        {
          return RateLimitPartition.GetNoLimiter("__no_limit");
        }

        // Partition by authenticated user; fall back to remote IP for an
        // unauthenticated caller (which v2 rejects with 401 anyway, but the
        // limiter still protects the auth path from a flood of bad tokens).
        var partitionKey =
          httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
          ?? httpContext.User.FindFirstValue("sub")
          ?? httpContext.Connection.RemoteIpAddress?.ToString()
          ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
          PermitLimit = options.PermitLimit,
          Window = TimeSpan.FromSeconds(options.WindowSeconds),
          QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
          QueueLimit = options.QueueLimit,
        });
      });
    });

    return services;
  }
}
