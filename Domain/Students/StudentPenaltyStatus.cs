namespace dotnet_campus_canteen.Domain.Students;

public sealed record StudentPenaltyStatus(
  bool IsRestricted,
  int NoShowCountLast30Days,
  DateTimeOffset? RestrictedUntil);
