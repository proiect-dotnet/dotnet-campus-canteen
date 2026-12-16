using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public record class GetMenuItemsResponse(
    Guid Id,
    decimal Price,
    Currency Currency,
    string Name,
    string ImgUrl,
    string? Description = null,
    IReadOnlyCollection<Ingredient>? Ingredients = null,
    IReadOnlyDictionary<Ingredient, int>? IngredientCounts = null,
    IReadOnlyCollection<Allergen>? Allergens = null,
    IReadOnlyCollection<string>? CustomAllergens = null,
    IReadOnlyCollection<string>? DietaryTags = null,
    double? AverageRating = null,
    int RatingCount = 0,
    // Optional, added by the feedback insights: smoothed (Bayesian) score, null below the minimum number of ratings.
    double? SmoothedRating = null,
    bool? EnoughRatings = null);
