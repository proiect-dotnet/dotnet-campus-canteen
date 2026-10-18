namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public record class GetMenuItemByIdResponse(Guid Id, decimal Price, string Name, string ImgUrl);
