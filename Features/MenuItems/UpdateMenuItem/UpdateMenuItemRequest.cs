using System.Text.Json.Serialization;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public record class UpdateMenuItemRequest
{
  public string Name { get; init; } = string.Empty;
  public string? Description { get; init; }
  public decimal Price { get; init; }
  public Currency? Currency { get; init; }
  public string? ImgUrl { get; init; }

  public UpdateMenuItemRequest()
  {
  }

  [JsonConstructor]
  public UpdateMenuItemRequest(string name, decimal price, string? description = null, Currency? currency = null, string? imgUrl = null)
  {
    Name = name;
    Price = price;
    Description = description;
    Currency = currency;
    ImgUrl = imgUrl;
  }

  public UpdateMenuItemRequest(decimal price, Currency currency, string name, string? imgUrl = null, string? description = null)
  {
    Price = price;
    Currency = currency;
    Name = name;
    ImgUrl = imgUrl;
    Description = description;
  }
}
