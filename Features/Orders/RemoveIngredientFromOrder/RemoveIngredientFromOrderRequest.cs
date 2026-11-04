using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;

public record RemoveIngredientFromOrderRequest(Guid MenuItemId, Ingredient Ingredient);
