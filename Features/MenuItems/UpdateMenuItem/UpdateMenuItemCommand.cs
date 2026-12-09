using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public record UpdateMenuItemCommand(
    Guid Id,
    string Name,
    string? Description,
    decimal Price,
    Currency? Currency,
    string? ImgUrl,
    IReadOnlyCollection<Ingredient>? Ingredients,
    IReadOnlyDictionary<Ingredient, int>? IngredientCounts = null,
    IReadOnlyCollection<Allergen>? ExplicitAllergens = null,
    IReadOnlyCollection<string>? CustomAllergens = null,
    IReadOnlyCollection<string>? DietaryTags = null);
