using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Payments;

public interface IPaymentRepository
{
  Task<Result> AddAsync(Payment payment);
  Task<Payment?> GetByOrderIdAsync(Guid orderId);
  Task<Payment?> GetByProviderReferenceAsync(string providerReference);
  Task<Result> UpdateAsync(Payment payment);
}
