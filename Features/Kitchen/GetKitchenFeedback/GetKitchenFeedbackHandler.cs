using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Kitchen.GetKitchenFeedback;

public record GetKitchenFeedbackQuery(int Limit = 20);

public record KitchenFeedbackItemDto(
  Guid Id,
  Guid OrderId,
  Guid StudentId,
  string StudentName,
  int Score,
  string? Comment,
  DateTimeOffset CreatedAt,
  IReadOnlyList<string> MenuItemNames);

public record GetKitchenFeedbackResponse(
  double? AverageScore,
  int TotalCount,
  IReadOnlyList<KitchenFeedbackItemDto> Items);

public class GetKitchenFeedbackHandler : IQueryHandler<GetKitchenFeedbackQuery, GetKitchenFeedbackResponse>
{
  private readonly IOrderFeedbackRepository _feedbackRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly ILogger<GetKitchenFeedbackHandler> _logger;

  public GetKitchenFeedbackHandler(
    IOrderFeedbackRepository feedbackRepo,
    IOrderRepository orderRepo,
    IStudentRepository studentRepo,
    IMenuItemRepository menuItemRepo,
    ILogger<GetKitchenFeedbackHandler> logger)
  {
    _feedbackRepo = feedbackRepo;
    _orderRepo = orderRepo;
    _studentRepo = studentRepo;
    _menuItemRepo = menuItemRepo;
    _logger = logger;
  }

  public async Task<Result<GetKitchenFeedbackResponse>> HandleAsync(GetKitchenFeedbackQuery query)
  {
    _logger.LogInformation("Fetching recent order feedback (limit: {Limit})", query.Limit);

    var allFeedback = await _feedbackRepo.GetAllAsync();
    var totalCount = allFeedback.Count;
    double? averageScore = totalCount > 0
      ? Math.Round(allFeedback.Average(f => f.Score), 1, MidpointRounding.AwayFromZero)
      : null;

    var limit = Math.Clamp(query.Limit, 1, 100);
    var recent = allFeedback
      .OrderByDescending(f => f.CreatedAt)
      .Take(limit)
      .ToList();

    if (recent.Count == 0)
    {
      return Result.Success(new GetKitchenFeedbackResponse(averageScore, totalCount, []));
    }

    var ordersById = new Dictionary<Guid, Order>();
    foreach (var orderId in recent.Select(f => f.OrderId).Distinct())
    {
      var order = await _orderRepo.GetByIdAsync(orderId);
      if (order is not null)
      {
        ordersById[orderId] = order;
      }
    }

    var menuItemIds = ordersById.Values
      .SelectMany(o => o.Lines.Select(l => l.MenuItemId))
      .Distinct()
      .ToList();

    var menuItemNames = menuItemIds.Count > 0
      ? (await _menuItemRepo.GetByIdsAsync(menuItemIds)).ToDictionary(m => m.Id, m => m.Name)
      : new Dictionary<Guid, string>();

    var studentNames = new Dictionary<Guid, string>();
    foreach (var studentId in recent.Select(f => f.StudentId).Distinct())
    {
      var student = await _studentRepo.GetByIdAsync(studentId);
      studentNames[studentId] = student is null ? "Student" : $"{student.FirstName} {student.LastName}";
    }

    var items = recent.Select(f =>
    {
      IReadOnlyList<string> dishNames = ordersById.TryGetValue(f.OrderId, out var order)
        ? order.Lines
            .Select(l => menuItemNames.GetValueOrDefault(l.MenuItemId, "Preparat"))
            .Distinct()
            .ToList()
        : [];

      return new KitchenFeedbackItemDto(
        f.Id,
        f.OrderId,
        f.StudentId,
        studentNames.GetValueOrDefault(f.StudentId, "Student"),
        f.Score,
        f.Comment,
        f.CreatedAt,
        dishNames);
    }).ToList().AsReadOnly();

    return Result.Success(new GetKitchenFeedbackResponse(averageScore, totalCount, items));
  }
}
