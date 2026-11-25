namespace dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;

public record GetStudentPenaltyStatusResponse(
  bool IsRestricted,
  int NoShowCountLast30Days,
  DateTimeOffset? RestrictedUntil);
