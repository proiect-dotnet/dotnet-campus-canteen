using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Me.SubmitOrderFeedback;

public class SubmitOrderFeedbackHandler : ICommandHandler<SubmitOrderFeedbackCommand, SubmitOrderFeedbackResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly IOrderFeedbackRepository _feedbackRepo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<SubmitOrderFeedbackHandler> _logger;

  public SubmitOrderFeedbackHandler(
    IStudentAccountRepository accountRepo,
    IOrderRepository orderRepo,
    IOrderFeedbackRepository feedbackRepo,
    TimeProvider timeProvider,
    ILogger<SubmitOrderFeedbackHandler> logger)
  {
    _accountRepo = accountRepo;
    _orderRepo = orderRepo;
    _feedbackRepo = feedbackRepo;
    _timeProvider = timeProvider;
    _logger = logger;
  }

  public async Task<Result<SubmitOrderFeedbackResponse>> HandleAsync(SubmitOrderFeedbackCommand command)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(command.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot submit feedback: {Message}", studentId.Error!.Message);
      return Result.Failure<SubmitOrderFeedbackResponse>(studentId.Error!);
    }

    var ownership = await _orderRepo.EnsureOwnOrderAsync(studentId.Value, command.OrderId);
    if (ownership.IsFailure)
    {
      _logger.LogWarning("Cannot submit feedback for Order {OrderId}: {Message}", command.OrderId, ownership.Error!.Message);
      return Result.Failure<SubmitOrderFeedbackResponse>(ownership.Error!);
    }

    var order = await _orderRepo.GetByIdAsync(command.OrderId);
    if (order is null)
    {
      return Result.Failure<SubmitOrderFeedbackResponse>(new Error("OrderNotFound", $"Order with ID {command.OrderId} was not found"));
    }

    var existing = await _feedbackRepo.GetByOrderIdAsync(command.OrderId);
    if (existing is not null)
    {
      var duplicateError = new Error("FeedbackAlreadyExists", $"Feedback for Order {command.OrderId} has already been submitted.");
      _logger.LogWarning("Duplicate feedback rejected for Order {OrderId}", command.OrderId);
      return Result.Failure<SubmitOrderFeedbackResponse>(duplicateError);
    }

    var feedbackResult = OrderFeedback.Create(
      Guid.NewGuid(),
      order,
      studentId.Value,
      command.Score,
      command.Comment,
      _timeProvider);

    if (feedbackResult.IsFailure)
    {
      _logger.LogWarning("Feedback validation failed for Order {OrderId}: {Message}", command.OrderId, feedbackResult.Error!.Message);
      return Result.Failure<SubmitOrderFeedbackResponse>(feedbackResult.Error!);
    }

    var feedback = feedbackResult.Value;
    var addResult = await _feedbackRepo.AddAsync(feedback);
    if (addResult.IsFailure)
    {
      _logger.LogWarning("Failed to save feedback for Order {OrderId}: {Message}", command.OrderId, addResult.Error!.Message);
      return Result.Failure<SubmitOrderFeedbackResponse>(addResult.Error!);
    }

    _logger.LogInformation("Submitted feedback {FeedbackId} with score {Score} for Order {OrderId}", feedback.Id, feedback.Score, feedback.OrderId);

    return Result.Success(new SubmitOrderFeedbackResponse(
      feedback.Id,
      feedback.OrderId,
      feedback.Score,
      feedback.Comment,
      feedback.CreatedAt));
  }
}
