using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.Orders;

public record OrderPriceDto(decimal Value, Currency Currency);
