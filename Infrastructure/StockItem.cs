using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Infrastructure;

public class StockItem
{
  public Ingredient Ingredient { get; set; }
  public int Quantity { get; set; }
  public decimal Price { get; set; }

  // Application-maintained optimistic concurrency token. SQLite has no native
  // rowversion/timestamp, so this int is bumped on every modify in
  // CampusCanteenDbContext.SaveChangesAsync and configured with IsConcurrencyToken().
  public int Version { get; set; }
}
