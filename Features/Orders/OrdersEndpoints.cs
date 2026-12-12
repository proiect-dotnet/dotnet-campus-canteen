using dotnet_campus_canteen.Features.Orders.CancelOrder;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.DeleteOrder;
using dotnet_campus_canteen.Features.Orders.GetOrderById;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Orders.GetOrderStatus;
using dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;
using dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;
using dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;
using dotnet_campus_canteen.Features.Orders.UpdateOrder;

namespace dotnet_campus_canteen.Features.Orders;

public static class OrdersEndpoints
{
  public static void MapOrdersEndpoints(this IEndpointRouteBuilder app)
  {
    var group = app.MapGroup("/api/v1/orders");

    CreateOrderEndpoint.Map(group);
    GetOrdersEndpoint.Map(group);
    GetOrderByIdEndpoint.Map(group);
    GetOrderStatusEndpoint.Map(group);
    UpdateOrderEndpoint.Map(group);
    CancelOrderEndpoint.Map(group);
    DeleteOrderEndpoint.Map(group);
    RemoveIngredientFromOrderEndpoint.Map(group);
    GetOrderReadyTimeEndpoint.Map(group);
    MarkOrderNoShowEndpoint.Map(group);
    ProcessExpiredOrdersEndpoint.Map(group);
  }
}
