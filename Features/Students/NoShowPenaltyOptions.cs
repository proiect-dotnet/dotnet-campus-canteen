using dotnet_campus_canteen.Domain.Students;

namespace dotnet_campus_canteen.Features.Students;

public class NoShowPenaltyOptions
{
  public const string SectionName = "NoShowPenalty";

  /// <summary>Number of no-shows within the lookback window that triggers a penalty.</summary>
  public int NoShowThreshold { get; set; } = NoShowPenaltyPolicy.DefaultNoShowThreshold;

  /// <summary>Trailing window, in days, over which no-shows are counted.</summary>
  public int LookbackWindowDays { get; set; } = NoShowPenaltyPolicy.DefaultLookbackWindowDays;

  /// <summary>Duration, in days, that an order restriction lasts.</summary>
  public int PenaltyDurationDays { get; set; } = NoShowPenaltyPolicy.DefaultPenaltyDurationDays;
}
