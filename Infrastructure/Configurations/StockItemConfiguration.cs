using dotnet_campus_canteen.Domain.Ingredients;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

public class StockItemConfiguration : IEntityTypeConfiguration<StockItem>
{
  public void Configure(EntityTypeBuilder<StockItem> builder)
  {
    builder.ToTable("Stocks");

    builder.HasKey(s => s.Ingredient);

    builder.Property(s => s.Ingredient)
      .HasConversion<string>()
      .IsRequired();

    builder.Property(s => s.Quantity)
      .IsRequired();

    builder.Property(s => s.Price)
      .IsRequired();

    // Application-maintained optimistic concurrency token (SQLite has no native
    // rowversion). Bumped in CampusCanteenDbContext.SaveChangesAsync for modified rows.
    builder.Property(s => s.Version)
      .IsConcurrencyToken();

    builder.HasData(
      new StockItem { Ingredient = Ingredient.Potato, Quantity = 100, Price = 2.50m },
      new StockItem { Ingredient = Ingredient.Bread, Quantity = 50, Price = 3.00m },
      new StockItem { Ingredient = Ingredient.Ketchup, Quantity = 200, Price = 1.50m },
      new StockItem { Ingredient = Ingredient.Mayo, Quantity = 150, Price = 1.50m },
      new StockItem { Ingredient = Ingredient.Chicken, Quantity = 40, Price = 12.00m },
      new StockItem { Ingredient = Ingredient.Cheese, Quantity = 60, Price = 5.00m },
      new StockItem { Ingredient = Ingredient.Lettuce, Quantity = 30, Price = 2.00m },
      new StockItem { Ingredient = Ingredient.Tomato, Quantity = 45, Price = 3.50m },
      new StockItem { Ingredient = Ingredient.Bun, Quantity = 80, Price = 2.00m },
      new StockItem { Ingredient = Ingredient.BeefPatty, Quantity = 50, Price = 10.00m },
      new StockItem { Ingredient = Ingredient.Egg, Quantity = 120, Price = 1.50m },
      new StockItem { Ingredient = Ingredient.Rice, Quantity = 90, Price = 4.00m }

    );
  }
}
