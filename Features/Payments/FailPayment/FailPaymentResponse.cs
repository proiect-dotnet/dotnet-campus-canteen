using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;

namespace dotnet_campus_canteen.Features.Payments.FailPayment;

public record FailPaymentResponse(
    Guid OrderId,
    OrderStatus OrderStatus,
    PaymentStatus PaymentStatus);
