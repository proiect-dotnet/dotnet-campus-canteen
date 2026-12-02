using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Me;

/// <summary>
/// The two checks every /api/v2/me handler needs: "which student is this account?"
/// and "does this order belong to that student?".
/// </summary>
public static class MeOwnership
{
  public static async Task<Result<Guid>> ResolveStudentIdAsync(this IStudentAccountRepository accounts, string userId)
  {
    var account = string.IsNullOrWhiteSpace(userId) ? null : await accounts.GetByUserIdAsync(userId);
    if (account is null)
    {
      return Result.Failure<Guid>(new Error("StudentProfileNotFound", "This account has no student profile yet"));
    }

    return Result.Success(account.StudentId);
  }

  /// <summary>
  /// Another student's order is reported exactly like a missing one (404),
  /// so order IDs of other students cannot be probed.
  /// </summary>
  public static async Task<Result> EnsureOwnOrderAsync(this IOrderRepository orders, Guid studentId, Guid orderId)
  {
    var order = await orders.GetByIdAsync(orderId);
    if (order is null || order.StudentId != studentId)
    {
      return Result.Failure(new Error("OrderNotFound", $"Order with ID {orderId} was not found"));
    }

    return Result.Success();
  }
}
