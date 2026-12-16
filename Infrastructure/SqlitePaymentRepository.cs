using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqlitePaymentRepository : IPaymentRepository
{
  private readonly CampusCanteenDbContext _context;

  public SqlitePaymentRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result> AddAsync(Payment payment)
  {
    try
    {
      var exists = await _context.Payments.AnyAsync(p => p.Id == payment.Id || p.OrderId == payment.OrderId);
      if (exists)
      {
        return Result.Failure(new Error("PaymentAlreadyExists", $"A Payment for Order {payment.OrderId} already exists"));
      }

      await _context.Payments.AddAsync(payment);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<Payment?> GetByOrderIdAsync(Guid orderId)
  {
    return await _context.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId);
  }

  public async Task<Payment?> GetByProviderReferenceAsync(string providerReference)
  {
    return await _context.Payments.FirstOrDefaultAsync(p => p.ProviderReference == providerReference);
  }

  public async Task<Result> UpdateAsync(Payment payment)
  {
    try
    {
      var entry = _context.Entry(payment);
      if (entry.State == EntityState.Detached)
      {
        var exists = await _context.Payments.AnyAsync(p => p.Id == payment.Id);
        if (!exists)
        {
          return Result.Failure(new Error("PaymentNotFound", $"Payment with ID {payment.Id} was not found"));
        }

        _context.Payments.Update(payment);
      }

      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }
}
