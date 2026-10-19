using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

public record class CreateMenuItemRequest(decimal Price, Currency Currency, string Name, string ImgUrl = "", string? Description = null);
