namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public record class UpdateMenuItemResponse(Guid Id, decimal Price, string Name, string ImgUrl);
