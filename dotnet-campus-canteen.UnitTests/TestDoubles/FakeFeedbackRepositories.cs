using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Tests.TestDoubles;

public sealed class FakeOrderFeedbackRepository : IOrderFeedbackRepository
{
    public List<OrderFeedback> Feedbacks { get; } = [];
    public Result AddResult { get; set; } = Result.Success();

    public Task<Result> AddAsync(OrderFeedback feedback)
    {
        if (AddResult.IsFailure)
        {
            return Task.FromResult(AddResult);
        }

        if (Feedbacks.Any(f => f.OrderId == feedback.OrderId))
        {
            return Task.FromResult(Result.Failure(
                new Error("FeedbackAlreadyExists", $"Feedback for Order {feedback.OrderId} has already been submitted.")));
        }

        Feedbacks.Add(feedback);
        return Task.FromResult(Result.Success());
    }

    public Task<OrderFeedback?> GetByOrderIdAsync(Guid orderId) =>
        Task.FromResult(Feedbacks.FirstOrDefault(f => f.OrderId == orderId));

    public Task<IReadOnlyList<OrderFeedback>> GetByOrderIdsAsync(IReadOnlyCollection<Guid> orderIds) =>
        Task.FromResult<IReadOnlyList<OrderFeedback>>(Feedbacks.Where(f => orderIds.Contains(f.OrderId)).ToList());

    public Task<IReadOnlyList<OrderFeedback>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<OrderFeedback>>(Feedbacks.ToList());

    public Task<IReadOnlyList<OrderFeedback>> GetRecentAsync(int limit) =>
        Task.FromResult<IReadOnlyList<OrderFeedback>>(
            Feedbacks.OrderByDescending(f => f.CreatedAt).Take(Math.Clamp(limit, 1, 100)).ToList());
}
