namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public record class GetMenuItemsResponse(Guid Id, decimal Price, string Name, string ImgUrl);
