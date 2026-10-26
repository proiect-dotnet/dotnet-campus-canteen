using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.Orders;

public record OrderLineDto(Guid MenuItemId, int Quantity, decimal UnitPrice, Currency Currency);
