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
    _lines[0].UnitPrice.Currency
  );

  public Order(Guid id, Guid studentId, PickupWindow pickupWindow, IEnumerable<OrderLine> lines)
  {
    Id = id;
    SetStudentId(studentId);
    SetPickupWindow(pickupWindow);
    SetLines(lines);
    Status = OrderStatus.Placed;
  }

  public void Cancel()
  {
    if (Status != OrderStatus.Placed)
    {
      throw new InvalidOrderStatusTransitionException($"Can't cancel Order when status is {Status} | Transition is only allowed from {OrderStatus.Placed}");
    }

    Status = OrderStatus.Cancelled;
  }

  public void MarkPickedUp()
  {
    if (Status != OrderStatus.Placed)
    {
      throw new InvalidOrderStatusTransitionException($"Can't mark Order as PickedUp when status is {Status} | Transition is only allowed from {OrderStatus.Placed}");
    }

    Status = OrderStatus.PickedUp;
  }

  public void MarkNoShow()
  {
    if (Status != OrderStatus.Placed)
    {
      throw new InvalidOrderStatusTransitionException($"Can't mark Order as NoShow when status is {Status} | Transition is only allowed from {OrderStatus.Placed}");
    }

    Status = OrderStatus.NoShow;
  }

  private void SetStudentId(Guid studentId)
  {
    if (studentId == Guid.Empty)
    {
      throw new InvalidOrderException($"Can't set Order.StudentId to an empty Guid | Provided StudentId: {studentId}");
    }

    StudentId = studentId;
  }

  private void SetPickupWindow(PickupWindow pickupWindow)
  {
    if (pickupWindow is null)
    {
      throw new InvalidOrderException("Can't set Order.PickupWindow to null");
    }

    PickupWindow = pickupWindow;
  }

  private void SetLines(IEnumerable<OrderLine> lines)
  {
    if (lines is null)
    {
      throw new InvalidOrderException("Can't create Order with null lines | Order must contain at least one line");
    }

    var linesList = lines.ToList();
    if (linesList.Count == 0)
    {
      throw new InvalidOrderException("Can't create Order without lines | Order must contain at least one line");
    }

    var duplicateGroup = linesList
      .GroupBy(line => line.MenuItemId)
      .FirstOrDefault(group => group.Count() > 1);

    if (duplicateGroup is not null)
    {
      throw new InvalidOrderException($"Can't create Order with duplicate MenuItemId | Duplicate MenuItemId: {duplicateGroup.Key}");
    }

    Currency firstCurrency = linesList[0].UnitPrice.Currency;
    bool hasMismatchedCurrency = linesList.Any(line => line.UnitPrice.Currency != firstCurrency);
    if (hasMismatchedCurrency)
    {
      throw new InvalidOrderException($"Can't create Order with lines having different currencies | Expected Currency: {firstCurrency}");
    }

    _lines.AddRange(linesList);
  }
}
