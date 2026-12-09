namespace dotnet_campus_canteen.Features.Me.SubmitOrderFeedback;

public record SubmitOrderFeedbackCommand(string UserId, Guid OrderId, int Score, string? Comment);
