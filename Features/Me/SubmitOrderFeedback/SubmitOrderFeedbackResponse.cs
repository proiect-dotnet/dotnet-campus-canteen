namespace dotnet_campus_canteen.Features.Me.SubmitOrderFeedback;

public record SubmitOrderFeedbackResponse(
  Guid Id,
  Guid OrderId,
  int Score,
  string? Comment,
  DateTimeOffset CreatedAt);
