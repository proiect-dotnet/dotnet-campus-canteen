using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public record CreateOrderLineRequest(
  Guid MenuItemId,
  int Quantity,
  IReadOnlyCollection<Ingredient>? RemovedIngredients = null);
