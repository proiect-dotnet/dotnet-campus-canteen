using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;

public record RemoveIngredientFromOrderResponse(
    Guid OrderId,
    Guid MenuItemId,
    Ingredient RemovedIngredient,
    IReadOnlyList<Ingredient> RemovedIngredients);
