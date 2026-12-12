namespace dotnet_campus_canteen.Features.Me.SubmitOrderFeedback;

public record SubmitOrderFeedbackRequest(int Score, string? Comment = null);
