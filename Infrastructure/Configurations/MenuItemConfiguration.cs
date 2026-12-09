using System.Text.Json;
using System.Text.Json.Serialization;
using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
  public void Configure(EntityTypeBuilder<MenuItem> builder)
  {
    builder.ToTable("MenuItems");

    builder.HasKey(m => m.Id);
    builder.HasIndex(m => m.Id);
    builder.HasIndex(m => m.Name);

    builder.Ignore(m => m.IngredientCounts);

    var jsonOptions = new JsonSerializerOptions
    {
      PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
      Converters = { new JsonStringEnumConverter() }
    };

    builder.Property(m => m.Price)
      .HasConversion(
        price => JsonSerializer.Serialize(price, jsonOptions),
        json => JsonSerializer.Deserialize<Price>(json, jsonOptions)!)
      .HasColumnType("TEXT")
      .IsRequired();

    var ingredientsComparer = new ValueComparer<IReadOnlyCollection<Ingredient>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
      c => c.ToList().AsReadOnly()
    );

    builder.Property(m => m.Ingredients)
      .HasConversion(
        ingredients => JsonSerializer.Serialize(ingredients, jsonOptions),
        json => JsonSerializer.Deserialize<List<Ingredient>>(json, jsonOptions) ?? new List<Ingredient>())
      .HasColumnType("TEXT")
      .Metadata.SetValueComparer(ingredientsComparer);

    var allergensComparer = new ValueComparer<IReadOnlyCollection<Allergen>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
      c => c.ToList().AsReadOnly()
    );

    builder.Property(m => m.ExplicitAllergens)
      .HasConversion(
        allergens => JsonSerializer.Serialize(allergens, jsonOptions),
        json => JsonSerializer.Deserialize<List<Allergen>>(json, jsonOptions) ?? new List<Allergen>())
      .HasColumnType("TEXT")
      .Metadata.SetValueComparer(allergensComparer);

    var stringListComparer = new ValueComparer<IReadOnlyCollection<string>>(
      (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
      c => c.Aggregate(0, (a, v) => HashCode.Combine(a, StringComparer.Ordinal.GetHashCode(v))),
      c => c.ToList().AsReadOnly()
    );

    builder.Property(m => m.CustomAllergens)
      .HasConversion(
        allergens => JsonSerializer.Serialize(allergens, jsonOptions),
        json => string.IsNullOrWhiteSpace(json)
          ? new List<string>()
          : JsonSerializer.Deserialize<List<string>>(json, jsonOptions) ?? new List<string>())
      .HasColumnType("TEXT")
      .HasDefaultValueSql("'[]'")
      .Metadata.SetValueComparer(stringListComparer);

    builder.Property(m => m.DietaryTags)
      .HasConversion(
        tags => JsonSerializer.Serialize(tags, jsonOptions),
        json => string.IsNullOrWhiteSpace(json)
          ? new List<string>()
          : JsonSerializer.Deserialize<List<string>>(json, jsonOptions) ?? new List<string>())
      .HasColumnType("TEXT")
      .HasDefaultValueSql("'[]'")
      .Metadata.SetValueComparer(stringListComparer);

    builder.Property(m => m.Name)
      .IsRequired()
      .HasMaxLength(200);

    builder.Property(m => m.Description)
      .HasMaxLength(1000);

    builder.Property(m => m.ImgUrl)
      .HasMaxLength(500);
  }
}
