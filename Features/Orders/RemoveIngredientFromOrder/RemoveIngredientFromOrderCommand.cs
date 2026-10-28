using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;

public record RemoveIngredientFromOrderCommand(Guid OrderId, Guid MenuItemId, Ingredient Ingredient);
