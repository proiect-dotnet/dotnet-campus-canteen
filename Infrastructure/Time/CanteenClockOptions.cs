namespace dotnet_campus_canteen.Infrastructure.Time;

/// <summary>
/// Configuration for the canteen's local time zone, under the <c>Canteen</c>
/// section. Bound from configuration; the default is the institution's zone so
/// the app is correct out of the box even on a UTC host.
/// </summary>
public sealed class CanteenClockOptions
{
  public const string SectionName = "Canteen";

  /// <summary>
  /// IANA (or Windows) time-zone id for the canteen's wall clock, e.g.
  /// <c>Europe/Bucharest</c>. .NET on both Linux and Windows resolves IANA ids
  /// since .NET 6, so the IANA name is used as the portable default.
  /// </summary>
  public string TimeZone { get; set; } = "Europe/Bucharest";
}
