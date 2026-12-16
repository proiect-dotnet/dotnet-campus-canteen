namespace dotnet_campus_canteen.Features.Feedback.GetMenuItemRatings;

/// <summary>Comments: recent comments per dish (0-10). Null uses FeedbackInsights:CommentsPerItem.</summary>
public record GetMenuItemRatingsQuery(int? Comments = null);
