using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

public record class CreateMenuItemRequest(
    decimal Price,
    Currency? Currency,
    string Name,
    string ImgUrl = "",
    string? Description = null,
    IReadOnlyCollection<Ingredient>? Ingredients = null,
    IReadOnlyDictionary<Ingredient, int>? IngredientCounts = null,
    IReadOnlyCollection<Allergen>? ExplicitAllergens = null,
    IReadOnlyCollection<string>? CustomAllergens = null,
    IReadOnlyCollection<string>? DietaryTags = null);
