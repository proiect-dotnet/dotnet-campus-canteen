using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Orders;

public class OrderLine
{
  public Guid Id { get; init; }

  public Guid MenuItemId { get; private set; }

  public int Quantity { get; private set; }

  public Price UnitPrice { get; private set; } = null!;

  public OrderLine(Guid id, Guid menuItemId, int quantity, Price unitPrice)
  {
    Id = id;
    MenuItemId = menuItemId;
    SetQuantity(quantity);
    UnitPrice = unitPrice;
  }

  private void SetQuantity(int quantity)
  {
    if (quantity <= 0)
    {
      throw new InvalidOrderLineQuantityException($"Can't set OrderLine.Quantity to a value less than or equal to 0 | Provided Quantity: {quantity}");
    }

    Quantity = quantity;
  }
}
