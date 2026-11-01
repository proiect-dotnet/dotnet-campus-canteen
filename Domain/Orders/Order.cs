using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Orders;

public class Order
{
  public Guid Id { get; init; }

  public Guid StudentId { get; private set; }

  public PickupWindow PickupWindow { get; private set; } = null!;

  public OrderStatus Status { get; private set; }

  private readonly List<OrderLine> _lines = [];

  public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();

  public Price Total => new(
    _lines.Sum(line => line.UnitPrice.Value * line.Quantity),
    _lines.Count > 0 ? _lines[0].UnitPrice.Currency : Currency.USD
  );

  private Order(Guid id, Guid studentId, PickupWindow pickupWindow, IEnumerable<OrderLine> lines)
  {
    Id = id;
    StudentId = studentId;
    PickupWindow = pickupWindow;
    _lines.AddRange(lines);
    Status = OrderStatus.Placed;
  }

  public static Result<Order> Create(Guid id, Guid studentId, PickupWindow pickupWindow, IEnumerable<OrderLine> lines)
  {
    if (studentId == Guid.Empty)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", $"Can't set Order.StudentId to an empty Guid | Provided StudentId: {studentId}"));
    }

    if (pickupWindow is null)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", "Can't set Order.PickupWindow to null"));
    }

    if (lines is null)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", "Can't create Order with null lines | Order must contain at least one line"));
    }

    var linesList = lines.ToList();
    if (linesList.Count == 0)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", "Can't create Order without lines | Order must contain at least one line"));
    }

    var duplicateGroup = linesList
      .GroupBy(line => line.MenuItemId)
      .FirstOrDefault(group => group.Count() > 1);

    if (duplicateGroup is not null)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", $"Can't create Order with duplicate MenuItemId | Duplicate MenuItemId: {duplicateGroup.Key}"));
    }

    Currency firstCurrency = linesList[0].UnitPrice.Currency;
    bool hasMismatchedCurrency = linesList.Any(line => line.UnitPrice.Currency != firstCurrency);
    if (hasMismatchedCurrency)
    {
      return Result.Failure<Order>(new Error("InvalidOrder", $"Can't create Order with lines having different currencies | Expected Currency: {firstCurrency}"));
    }

    return Result.Success(new Order(id, studentId, pickupWindow, linesList));
  }

  public Result MarkCooking()
  {
    if (Status != OrderStatus.Placed)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as Cooking when status is {Status} | Transition is only allowed from {OrderStatus.Placed}"));
    }

    Status = OrderStatus.Cooking;
    return Result.Success();
  }

  public Result MarkReady()
  {
    if (Status != OrderStatus.Cooking)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as Ready when status is {Status} | Transition is only allowed from {OrderStatus.Cooking}"));
    }

    Status = OrderStatus.Ready;
    return Result.Success();
  }

  public Result Cancel()
  {
    if (Status != OrderStatus.Placed)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't cancel Order when status is {Status} | Transition is only allowed from {OrderStatus.Placed}"));
    }

    Status = OrderStatus.Cancelled;
    return Result.Success();
  }

  public Result MarkPickedUp()
  {
    if (Status != OrderStatus.Placed && Status != OrderStatus.Cooking && Status != OrderStatus.Ready)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as PickedUp when status is {Status} | Transition is only allowed from {OrderStatus.Placed}, {OrderStatus.Cooking}, or {OrderStatus.Ready}"));
    }

    Status = OrderStatus.PickedUp;
    return Result.Success();
  }

  public Result MarkNoShow()
  {
    if (Status != OrderStatus.Placed && Status != OrderStatus.Cooking && Status != OrderStatus.Ready)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Can't mark Order as NoShow when status is {Status} | Transition is only allowed from {OrderStatus.Placed}, {OrderStatus.Cooking}, or {OrderStatus.Ready}"));
    }

    Status = OrderStatus.NoShow;
    return Result.Success();
  }

  public Result RemoveIngredientFromLine(Guid lineOrMenuItemId, Ingredient ingredient, MenuItem menuItem)
  {
    if (Status != OrderStatus.Placed)
    {
      return Result.Failure(new Error("InvalidOrderStatusTransition", $"Cannot modify ingredients for Order when status is {Status} | Modifications are only allowed when status is {OrderStatus.Placed}"));
    }

    var line = _lines.FirstOrDefault(l => l.Id == lineOrMenuItemId || l.MenuItemId == lineOrMenuItemId);
    if (line is null)
    {
      return Result.Failure(new Error("OrderLineNotFound", $"Order line with ID {lineOrMenuItemId} was not found in Order {Id}"));
    }

    return line.RemoveIngredient(ingredient, menuItem.Ingredients);
  }
}
