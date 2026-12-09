using dotnet_campus_canteen.Domain.Allergens;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public record GetMenuItemsQuery(
    bool? OnlyAvailable,
    IReadOnlyCollection<Allergen>? ExcludeAllergens = null,
    string? DietaryTag = null);
