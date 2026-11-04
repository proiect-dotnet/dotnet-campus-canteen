using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Orders;

public class OrderLine
{
  public Guid Id { get; init; }

  public Guid MenuItemId { get; private set; }

  public int Quantity { get; private set; }

  public Price UnitPrice { get; private set; } = null!;

  private readonly List<Ingredient> _removedIngredients = [];

  public IReadOnlyList<Ingredient> RemovedIngredients => _removedIngredients.AsReadOnly();

  private OrderLine(Guid id, Guid menuItemId, int quantity, Price unitPrice, IEnumerable<Ingredient>? removedIngredients = null)
  {
    Id = id;
    MenuItemId = menuItemId;
    Quantity = quantity;
    UnitPrice = unitPrice;
    if (removedIngredients is not null)
    {
      _removedIngredients.AddRange(removedIngredients);
    }
  }

  public static Result<OrderLine> Create(Guid id, Guid menuItemId, int quantity, Price unitPrice, IEnumerable<Ingredient>? removedIngredients = null)
  {
    if (quantity <= 0)
    {
      return Result.Failure<OrderLine>(new Error(
        "InvalidOrderLineQuantity",
        $"Can't set OrderLine.Quantity to a value less than or equal to 0 | Provided Quantity: {quantity}"));
    }

    return Result.Success(new OrderLine(id, menuItemId, quantity, unitPrice, removedIngredients));
  }

  public Result RemoveIngredient(Ingredient ingredient, IReadOnlyCollection<Ingredient> menuItemIngredients)
  {
    if (!menuItemIngredients.Contains(ingredient))
    {
      return Result.Failure(new Error(
        "InvalidRemovedIngredient",
        $"Cannot remove ingredient '{ingredient}' because it is not part of the MenuItem"));
    }

    int countInItem = menuItemIngredients.Count(i => i == ingredient);
    int countRemoved = _removedIngredients.Count(i => i == ingredient);
    if (countRemoved >= countInItem)
    {
      return Result.Failure(new Error(
        "InvalidRemovedIngredient",
        $"Cannot remove ingredient '{ingredient}' because all occurrences have already been removed"));
    }

    _removedIngredients.Add(ingredient);
    return Result.Success();
  }
}
