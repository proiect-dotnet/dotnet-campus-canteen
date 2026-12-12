using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Orders;

public class OrderFeedback
{
  public const int MinScore = 1;
  public const int MaxScore = 5;
  public const int MaxCommentLength = 500;

  public Guid Id { get; init; }

  public Guid OrderId { get; private set; }

  public Guid StudentId { get; private set; }

  public int Score { get; private set; }

  public string? Comment { get; private set; }

  public DateTimeOffset CreatedAt { get; private set; }

  private OrderFeedback()
  {
  }

  public static Result<OrderFeedback> Create(
    Guid id,
    Order order,
    Guid studentId,
    int score,
    string? comment,
    TimeProvider? timeProvider = null)
  {
    if (id == Guid.Empty)
    {
      return Result.Failure<OrderFeedback>(new Error("InvalidFeedbackId", "Feedback ID cannot be empty."));
    }

    if (order is null)
    {
      return Result.Failure<OrderFeedback>(new Error("OrderNotFound", "Order was not found."));
    }

    if (studentId == Guid.Empty || order.StudentId != studentId)
    {
      return Result.Failure<OrderFeedback>(
        new Error("ForbiddenOrderFeedback", "Cannot submit feedback for an order that belongs to another student."));
    }

    if (order.Status != OrderStatus.PickedUp)
    {
      return Result.Failure<OrderFeedback>(
        new Error(
          "InvalidOrderStatusForFeedback",
          $"Feedback can only be submitted for PickedUp orders. Current status: {order.Status}."));
    }

    if (score < MinScore || score > MaxScore)
    {
      return Result.Failure<OrderFeedback>(
        new Error(
          "InvalidFeedbackScore",
          $"Feedback score must be between {MinScore} and {MaxScore}. Provided score: {score}."));
    }

    var normalizedComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
    if (normalizedComment is not null && normalizedComment.Length > MaxCommentLength)
    {
      return Result.Failure<OrderFeedback>(
        new Error(
          "InvalidFeedbackComment",
          $"Feedback comment cannot exceed {MaxCommentLength} characters."));
    }

    var createdAt = (timeProvider ?? TimeProvider.System).GetUtcNow();

    return Result.Success(new OrderFeedback
    {
      Id = id,
      OrderId = order.Id,
      StudentId = studentId,
      Score = score,
      Comment = normalizedComment,
      CreatedAt = createdAt,
    });
  }
}
