namespace dotnet_campus_canteen.Domain.MenuItems;

public class MenuItem
{
  public Guid Id { get; init; }

  public Price Price { get; private set; } = null!;

  public string Name { get; private set; } = null!;

  public string ImgUrl { get; private set; } = null!;

  public MenuItem(Guid id, Price price, string name, string imgUrl)
  {
    Id = id;
    SetPrice(price);
    SetName(name);
    SetImgUrl(imgUrl);
  }

  public void SetPrice(Price price)
  {
    if (price.Value < 0)
    {
      throw new InvalidMenuItemPriceException($"Can't set MenuItem.Price to a negative price | Provided Price: {price.Value} {price.Currency}");
    }

    Price = price;
  }

  public void SetName(string name)
  {
    if (name.Length == 0)
    {
      throw new InvalidMenuItemNameException($"Can't set MenuItem.Name to a blank string | Provided Name: {name}");
    }

    Name = name;
  }

  public void SetImgUrl(string imgUrl)
  {
    bool isValidUrl = Uri.TryCreate(imgUrl, UriKind.Absolute, out Uri? uriResult)
                      && (uriResult.Scheme == Uri.UriSchemeHttp || uriResult.Scheme == Uri.UriSchemeHttps);
    if (!isValidUrl)
    {
      throw new InvalidMenuItemImgUrlException($"Can't set MenuItem.ImgUrl to an invalid URL | Provided URL : {imgUrl}");
    }

    ImgUrl = imgUrl;
  }
}
