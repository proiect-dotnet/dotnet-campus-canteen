using System.Text.Json.Serialization;
using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public record class UpdateMenuItemRequest
{
  public string Name { get; init; } = string.Empty;
  public string? Description { get; init; }
  public decimal Price { get; init; }
  public Currency? Currency { get; init; }
  public string? ImgUrl { get; init; }
  public IReadOnlyCollection<Ingredient>? Ingredients { get; init; }
  public IReadOnlyDictionary<Ingredient, int>? IngredientCounts { get; init; }
  public IReadOnlyCollection<Allergen>? ExplicitAllergens { get; init; }
  public IReadOnlyCollection<string>? CustomAllergens { get; init; }
  public IReadOnlyCollection<string>? DietaryTags { get; init; }

  public UpdateMenuItemRequest()
  {
  }

  [JsonConstructor]
  public UpdateMenuItemRequest(
    string name,
    decimal price,
    string? description = null,
    Currency? currency = null,
    string? imgUrl = null,
    IReadOnlyCollection<Ingredient>? ingredients = null,
    IReadOnlyDictionary<Ingredient, int>? ingredientCounts = null,
    IReadOnlyCollection<Allergen>? explicitAllergens = null,
    IReadOnlyCollection<string>? customAllergens = null,
    IReadOnlyCollection<string>? dietaryTags = null)
  {
    Name = name;
    Price = price;
    Description = description;
    Currency = currency;
    ImgUrl = imgUrl;
    Ingredients = ingredients;
    IngredientCounts = ingredientCounts;
    ExplicitAllergens = explicitAllergens;
    CustomAllergens = customAllergens;
    DietaryTags = dietaryTags;
  }

  public UpdateMenuItemRequest(
    decimal price,
    Currency currency,
    string name,
    string? imgUrl = null,
    string? description = null,
    IReadOnlyCollection<Ingredient>? ingredients = null,
    IReadOnlyDictionary<Ingredient, int>? ingredientCounts = null,
    IReadOnlyCollection<Allergen>? explicitAllergens = null,
    IReadOnlyCollection<string>? customAllergens = null,
    IReadOnlyCollection<string>? dietaryTags = null)
  {
    Price = price;
    Currency = currency;
    Name = name;
    ImgUrl = imgUrl;
    Description = description;
    Ingredients = ingredients;
    IngredientCounts = ingredientCounts;
    ExplicitAllergens = explicitAllergens;
    CustomAllergens = customAllergens;
    DietaryTags = dietaryTags;
  }
}
