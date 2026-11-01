using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.Forecasting;

public record IngredientNeed(Ingredient Ingredient, int Needed, int InStock, int Shortage);
