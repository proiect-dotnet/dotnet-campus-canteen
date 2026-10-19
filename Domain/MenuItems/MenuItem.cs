namespace dotnet_campus_canteen.Domain.MenuItems;

public class MenuItem
{
  public Guid Id { get; init; }

  public Price Price { get; private set; } = null!;

  public string Name { get; private set; } = null!;

  public string? Description { get; private set; }

  public string ImgUrl { get; private set; } = string.Empty;

  public MenuItem(Guid id, Price price, string name, string imgUrl = "", string? description = null)
  {
    Id = id;
    ValidatePrice(price);
    ValidateName(name);
    if (!string.IsNullOrEmpty(imgUrl))
    {
      ValidateImgUrl(imgUrl);
    }

    Price = price;
    Name = name;
    ImgUrl = imgUrl;
    Description = description;
  }

  public void SetPrice(Price price)
  {
    ValidatePrice(price);
    Price = price;
  }

  public void SetName(string name)
  {
    ValidateName(name);
    Name = name;
  }

  public void SetDescription(string? description)
  {
    Description = description;
  }

  public void SetImgUrl(string imgUrl)
  {
    ValidateImgUrl(imgUrl);
    ImgUrl = imgUrl;
  }

  public void Update(string name, Price price, string? description = null, string? imgUrl = null)
  {
    ValidateName(name);
    ValidatePrice(price);
    if (!string.IsNullOrEmpty(imgUrl))
    {
      ValidateImgUrl(imgUrl);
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
  }

  public void Update(string name, string? description, Price price, string? imgUrl = null)
  {
    Update(name, price, description, imgUrl);
  }

  public void UpdateDetails(string name, Price price, string? description = null, string? imgUrl = null)
  {
    Update(name, price, description, imgUrl);
  }

  public void UpdateDetails(string name, string? description, Price price, string? imgUrl = null)
  {
    Update(name, price, description, imgUrl);
  }

  public static void ValidatePrice(Price price)
  {
    if (price is null || price.Value < 0)
    {
      throw new InvalidMenuItemPriceException($"Can't set MenuItem.Price to a negative price | Provided Price: {price?.Value} {price?.Currency}");
    }
  }

  public static void ValidateName(string name)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      throw new InvalidMenuItemNameException($"Can't set MenuItem.Name to a blank string | Provided Name: {name}");
    }
  }

  public static void ValidateImgUrl(string imgUrl)
  {
    bool isValidUrl = Uri.TryCreate(imgUrl, UriKind.Absolute, out Uri? uriResult)
                      && (uriResult.Scheme == Uri.UriSchemeHttp || uriResult.Scheme == Uri.UriSchemeHttps);
    if (!isValidUrl)
    {
      throw new InvalidMenuItemImgUrlException($"Can't set MenuItem.ImgUrl to an invalid URL | Provided URL : {imgUrl}");
    }
  }
}
