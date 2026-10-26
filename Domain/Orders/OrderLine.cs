using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Orders;

public class OrderLine
{
  public Guid Id { get; init; }

  public Guid MenuItemId { get; private set; }

  public int Quantity { get; private set; }

  public Price UnitPrice { get; private set; } = null!;

  private OrderLine(Guid id, Guid menuItemId, int quantity, Price unitPrice)
  {
    Id = id;
    MenuItemId = menuItemId;
    Quantity = quantity;
    UnitPrice = unitPrice;
  }

  public static Result<OrderLine> Create(Guid id, Guid menuItemId, int quantity, Price unitPrice)
  {
    if (quantity <= 0)
    {
      return Result.Failure<OrderLine>(new Error(
        "InvalidOrderLineQuantity",
        $"Can't set OrderLine.Quantity to a value less than or equal to 0 | Provided Quantity: {quantity}"));
    }

    return Result.Success(new OrderLine(id, menuItemId, quantity, unitPrice));
  }
}
