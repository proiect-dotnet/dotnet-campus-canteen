namespace dotnet_campus_canteen.Infrastructure.RateLimiting;

/// <summary>
/// Options for the fixed-window rate limiter applied to the authenticated
/// <c>/api/v2</c> surface. Bound from the <c>RateLimiting</c> section of
/// configuration; every value has a safe built-in default so the limiter works
/// with no configuration present.
/// </summary>
public sealed class RateLimitingOptions
{
  public const string SectionName = "RateLimiting";

  /// <summary>
  /// Master switch. When <c>false</c> the limiter middleware is still registered
  /// but every request falls through a no-op policy, so nothing is throttled.
  /// The Testing environment turns this off so tests are never rate limited.
  /// </summary>
  public bool Enabled { get; set; } = true;

  /// <summary>Length of the fixed window, in seconds. Default 60.</summary>
  public int WindowSeconds { get; set; } = 60;

  /// <summary>
  /// Maximum requests one partition may make inside a window. A partition is a
  /// single authenticated user (by token <c>sub</c>), falling back to the remote
  /// IP for an unauthenticated caller. Default 100.
  /// </summary>
  public int PermitLimit { get; set; } = 100;

  /// <summary>
  /// How many waiting requests are queued once the permit limit is hit, before
  /// callers get <c>429</c> immediately. Default 0 (reject at once, no queue).
  /// </summary>
  public int QueueLimit { get; set; } = 0;
}
