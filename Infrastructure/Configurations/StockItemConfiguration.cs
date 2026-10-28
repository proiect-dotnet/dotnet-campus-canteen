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
      .HasPrecision(18, 2)
      .IsRequired();

    builder.HasData(
      new StockItem(Ingredient.Potato, 100, 2.50m),
      new StockItem(Ingredient.Bread, 50, 3.00m),
      new StockItem(Ingredient.Ketchup, 200, 1.50m),
      new StockItem(Ingredient.Mayo, 150, 1.50m),
      new StockItem(Ingredient.Chicken, 40, 12.00m),
      new StockItem(Ingredient.Cheese, 60, 5.00m),
      new StockItem(Ingredient.Lettuce, 30, 2.00m),
      new StockItem(Ingredient.Tomato, 45, 3.50m),
      new StockItem(Ingredient.Bun, 80, 2.00m),
      new StockItem(Ingredient.BeefPatty, 50, 10.00m),
      new StockItem(Ingredient.Egg, 120, 1.50m),
      new StockItem(Ingredient.Rice, 90, 4.00m)
    );
  }
}
