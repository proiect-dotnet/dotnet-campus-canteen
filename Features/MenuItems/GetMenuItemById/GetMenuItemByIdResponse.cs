using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public record class GetMenuItemByIdResponse(Guid Id, decimal Price, Currency Currency, string Name, string ImgUrl, string? Description = null);
