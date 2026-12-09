using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.MenuItems;

public class MenuItem
{
  public Guid Id { get; init; }

  public Price Price { get; private set; } = null!;

  public string Name { get; private set; } = null!;

  public string? Description { get; private set; }

  public string ImgUrl { get; private set; } = string.Empty;

  public IReadOnlyCollection<Ingredient> Ingredients { get; private set; } = [];

  public IReadOnlyCollection<Allergen> ExplicitAllergens { get; private set; } = [];

  public IReadOnlyCollection<string> CustomAllergens { get; private set; } = [];

  public IReadOnlyCollection<string> DietaryTags { get; private set; } = [];

  public IReadOnlyCollection<Allergen> GetAllergens() =>
    IngredientAllergens.GetAllergens(Ingredients, ExplicitAllergens);

  public IReadOnlyCollection<Allergen> GetAllergens(IEnumerable<Ingredient>? removedIngredients)
  {
    if (removedIngredients is null)
    {
      return GetAllergens();
    }

    var remaining = Ingredients.ToList();
    foreach (var removed in removedIngredients)
    {
      remaining.Remove(removed);
    }

    return IngredientAllergens.GetAllergens(remaining, ExplicitAllergens);
  }

  public IReadOnlyDictionary<Ingredient, int> IngredientCounts =>
    Ingredients.GroupBy(i => i).ToDictionary(g => g.Key, g => g.Count());

  public static IReadOnlyCollection<Ingredient> ExpandIngredientCounts(IReadOnlyDictionary<Ingredient, int>? counts)
  {
    if (counts is null) return [];
    var list = new List<Ingredient>();
    foreach (var (ing, count) in counts)
    {
      for (int i = 0; i < count; i++)
      {
        list.Add(ing);
      }
    }
    return list;
  }

  private MenuItem()
  {
  }

  private MenuItem(
    Guid id,
    Price price,
    string name,
    string imgUrl = "",
    string? description = null,
    IReadOnlyCollection<Ingredient>? ingredients = null,
    IReadOnlyCollection<Allergen>? explicitAllergens = null,
    IReadOnlyCollection<string>? customAllergens = null,
    IReadOnlyCollection<string>? dietaryTags = null)
  {
    Id = id;
    Price = price;
    Name = name;
    ImgUrl = imgUrl;
    Description = description;
    Ingredients = ingredients ?? [];
    ExplicitAllergens = explicitAllergens?.Distinct().ToList().AsReadOnly() ?? [];
    CustomAllergens = customAllergens ?? [];
    DietaryTags = dietaryTags ?? [];
  }

  public static Result<MenuItem> Create(
    Guid id,
    Price price,
    string name,
    string imgUrl = "",
    string? description = null,
    IReadOnlyCollection<Ingredient>? ingredients = null,
    IReadOnlyCollection<Allergen>? explicitAllergens = null,
    IReadOnlyCollection<string>? customAllergens = null,
    IReadOnlyCollection<string>? dietaryTags = null)
  {
    var priceValidation = ValidatePrice(price);
    if (priceValidation.IsFailure)
    {
      return Result.Failure<MenuItem>(priceValidation.Error!);
    }

    var nameValidation = ValidateName(name);
    if (nameValidation.IsFailure)
    {
      return Result.Failure<MenuItem>(nameValidation.Error!);
    }

    if (!string.IsNullOrEmpty(imgUrl))
    {
      var imgValidation = ValidateImgUrl(imgUrl);
      if (imgValidation.IsFailure)
      {
        return Result.Failure<MenuItem>(imgValidation.Error!);
      }
    }

    if (explicitAllergens is not null)
    {
      var allergenValidation = ValidateAllergens(explicitAllergens);
      if (allergenValidation.IsFailure)
      {
        return Result.Failure<MenuItem>(allergenValidation.Error!);
      }
    }

    var customValidation = CustomAllergenRules.NormalizeAndValidate(customAllergens);
    if (customValidation.IsFailure)
    {
      return Result.Failure<MenuItem>(customValidation.Error!);
    }

    var dietaryValidation = MenuItems.DietaryTags.NormalizeAndValidate(dietaryTags);
    if (dietaryValidation.IsFailure)
    {
      return Result.Failure<MenuItem>(dietaryValidation.Error!);
    }

    return Result.Success(new MenuItem(
      id,
      price,
      name,
      imgUrl,
      description,
      ingredients,
      explicitAllergens,
      customValidation.Value,
      dietaryValidation.Value));
  }

  public Result SetPrice(Price price)
  {
    var validation = ValidatePrice(price);
    if (validation.IsFailure)
    {
      return validation;
    }

    Price = price;
    return Result.Success();
  }

  public Result SetName(string name)
  {
    var validation = ValidateName(name);
    if (validation.IsFailure)
    {
      return validation;
    }

    Name = name;
    return Result.Success();
  }

  public Result SetImgUrl(string imgUrl)
  {
    var validation = ValidateImgUrl(imgUrl);
    if (validation.IsFailure)
    {
      return validation;
    }

    ImgUrl = imgUrl;
    return Result.Success();
  }

  public Result Update(
    string name,
    Price price,
    string? description = null,
    string? imgUrl = null,
    IReadOnlyCollection<Ingredient>? ingredients = null,
    IReadOnlyCollection<Allergen>? explicitAllergens = null,
    IReadOnlyCollection<string>? customAllergens = null,
    IReadOnlyCollection<string>? dietaryTags = null)
  {
    var nameValidation = ValidateName(name);
    if (nameValidation.IsFailure)
    {
      return nameValidation;
    }

    var priceValidation = ValidatePrice(price);
    if (priceValidation.IsFailure)
    {
      return priceValidation;
    }

    if (!string.IsNullOrEmpty(imgUrl))
    {
      var imgValidation = ValidateImgUrl(imgUrl);
      if (imgValidation.IsFailure)
      {
        return imgValidation;
      }
    }

    if (explicitAllergens is not null)
    {
      var allergenValidation = ValidateAllergens(explicitAllergens);
      if (allergenValidation.IsFailure)
      {
        return allergenValidation;
      }
    }

    IReadOnlyCollection<string>? normalizedCustom = null;
    if (customAllergens is not null)
    {
      var customValidation = CustomAllergenRules.NormalizeAndValidate(customAllergens);
      if (customValidation.IsFailure)
      {
        return customValidation;
      }
      normalizedCustom = customValidation.Value;
    }

    IReadOnlyCollection<string>? normalizedDietary = null;
    if (dietaryTags is not null)
    {
      var dietaryValidation = MenuItems.DietaryTags.NormalizeAndValidate(dietaryTags);
      if (dietaryValidation.IsFailure)
      {
        return dietaryValidation;
      }
      normalizedDietary = dietaryValidation.Value;
    }

    Name = name;
    Price = price;
    if (description is not null)
    {
      Description = description;
    }
    if (!string.IsNullOrEmpty(imgUrl))
    {
      ImgUrl = imgUrl;
    }
    if (ingredients is not null)
    {
      Ingredients = ingredients;
    }
    if (explicitAllergens is not null)
    {
      ExplicitAllergens = explicitAllergens.Distinct().ToList().AsReadOnly();
    }
    if (normalizedCustom is not null)
    {
      CustomAllergens = normalizedCustom;
    }
    if (normalizedDietary is not null)
    {
      DietaryTags = normalizedDietary;
    }

    return Result.Success();
  }

  public Result UpdateDetails(
    string name,
    Price price,
    string? description = null,
    string? imgUrl = null,
    IReadOnlyCollection<Ingredient>? ingredients = null,
    IReadOnlyCollection<Allergen>? explicitAllergens = null,
    IReadOnlyCollection<string>? customAllergens = null,
    IReadOnlyCollection<string>? dietaryTags = null)
  {
    return Update(name, price, description, imgUrl, ingredients, explicitAllergens, customAllergens, dietaryTags);
  }

  public Result SetCustomAllergens(IEnumerable<string>? customAllergens)
  {
    var validation = CustomAllergenRules.NormalizeAndValidate(customAllergens);
    if (validation.IsFailure)
    {
      return validation;
    }

    CustomAllergens = validation.Value;
    return Result.Success();
  }

  public Result SetDietaryTags(IEnumerable<string>? dietaryTags)
  {
    var validation = MenuItems.DietaryTags.NormalizeAndValidate(dietaryTags);
    if (validation.IsFailure)
    {
      return validation;
    }

    DietaryTags = validation.Value;
    return Result.Success();
  }

  public Result SetExplicitAllergens(IReadOnlyCollection<Allergen> explicitAllergens)
  {
    var validation = ValidateAllergens(explicitAllergens);
    if (validation.IsFailure)
    {
      return validation;
    }

    ExplicitAllergens = explicitAllergens.Distinct().ToList().AsReadOnly();
    return Result.Success();
  }

  public static Result ValidateAllergens(IEnumerable<Allergen>? allergens)
  {
    if (allergens is null)
    {
      return Result.Failure(new Error("InvalidMenuItemAllergens", "Allergens collection cannot be null."));
    }

    foreach (var allergen in allergens)
    {
      if (!Enum.IsDefined(allergen))
      {
        return Result.Failure(new Error("InvalidAllergen", $"Invalid allergen value: {allergen}"));
      }
    }

    return Result.Success();
  }

  public static Result ValidatePrice(Price price)
  {
    if (price is null || price.Value < 0)
    {
      return Result.Failure(new Error("InvalidMenuItemPrice", $"Can't set MenuItem.Price to a negative price | Provided Price: {price?.Value} {price?.Currency}"));
    }

    return Result.Success();
  }

  public static Result ValidateName(string name)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      return Result.Failure(new Error("InvalidMenuItemName", $"Can't set MenuItem.Name to a blank string | Provided Name: {name}"));
    }

    return Result.Success();
  }

  public static Result ValidateImgUrl(string imgUrl)
  {
    bool isValidUrl = Uri.TryCreate(imgUrl, UriKind.Absolute, out Uri? uriResult)
                      && (uriResult.Scheme == Uri.UriSchemeHttp || uriResult.Scheme == Uri.UriSchemeHttps);
    if (!isValidUrl)
    {
      return Result.Failure(new Error("InvalidMenuItemImgUrl", $"Can't set MenuItem.ImgUrl to an invalid URL | Provided URL : {imgUrl}"));
    }

    return Result.Success();
  }
}
