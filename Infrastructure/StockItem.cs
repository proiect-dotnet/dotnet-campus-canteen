using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Infrastructure;

public class StockItem
{
  public Ingredient Ingredient { get; set; }
  public int Quantity { get; set; }
  public decimal Price { get; set; }
}
