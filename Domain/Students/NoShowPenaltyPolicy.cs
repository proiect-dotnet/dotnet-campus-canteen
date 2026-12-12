using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Domain.Students;

/// <summary>
/// Evaluates temporary order bans triggered by repeated uncollected (NoShow) orders.
/// </summary>
public static class NoShowPenaltyPolicy
{
  public const int DefaultNoShowThreshold = 3;
  public const int DefaultLookbackWindowDays = 30;
  public const int DefaultPenaltyDurationDays = 7;

  public const int NoShowThreshold = DefaultNoShowThreshold;
  public static readonly TimeSpan LookbackWindow = TimeSpan.FromDays(DefaultLookbackWindowDays);
  public static readonly TimeSpan PenaltyDuration = TimeSpan.FromDays(DefaultPenaltyDurationDays);

  public static StudentPenaltyStatus Evaluate(
    IEnumerable<DateTimeOffset> noShowTimestamps,
    TimeProvider timeProvider)
  {
    ArgumentNullException.ThrowIfNull(noShowTimestamps);
    ArgumentNullException.ThrowIfNull(timeProvider);

    var now = timeProvider.GetUtcNow();
    var windowStart = now - LookbackWindow;

    var recentNoShows = noShowTimestamps
      .Where(timestamp => timestamp >= windowStart)
      .ToList();

    var noShowCount = recentNoShows.Count;
    if (noShowCount < NoShowThreshold)
    {
      return new StudentPenaltyStatus(false, noShowCount, null);
    }

    var lastNoShowAt = recentNoShows.Max();
    var restrictedUntil = lastNoShowAt + PenaltyDuration;
    var isRestricted = now < restrictedUntil;

    return new StudentPenaltyStatus(
      isRestricted,
      noShowCount,
      isRestricted ? restrictedUntil : null);
  }

  public static StudentPenaltyStatus Evaluate(
    IEnumerable<Order> studentOrders,
    TimeProvider timeProvider)
  {
    ArgumentNullException.ThrowIfNull(studentOrders);
    ArgumentNullException.ThrowIfNull(timeProvider);

    var noShowTimestamps = studentOrders
      .Where(order => order.Status == OrderStatus.NoShow)
      .Select(order => order.GetNoShowTimestamp());

    return Evaluate(noShowTimestamps, timeProvider);
  }

  public static Result EnsureStudentCanPlaceOrder(
    IEnumerable<DateTimeOffset> noShowTimestamps,
    TimeProvider timeProvider)
  {
    if (timeProvider is null)
    {
      return Result.Failure(new Error("InvalidTimeProvider", "TimeProvider cannot be null"));
    }

    if (noShowTimestamps is null)
    {
      return Result.Failure(new Error("InvalidNoShowHistory", "No-show history cannot be null"));
    }

    var status = Evaluate(noShowTimestamps, timeProvider);
    if (status.IsRestricted)
    {
      return Result.Failure(new Error(
        "StudentSuspendedDueToNoShows",
        $"Student account is temporarily suspended due to {status.NoShowCountLast30Days} no-show orders in the last 30 days. Restriction expires at {status.RestrictedUntil:O}."));
    }

    return Result.Success();
  }

  public static Result EnsureStudentCanPlaceOrder(
    IEnumerable<Order> studentOrders,
    TimeProvider timeProvider)
  {
    if (timeProvider is null)
    {
      return Result.Failure(new Error("InvalidTimeProvider", "TimeProvider cannot be null"));
    }

    if (studentOrders is null)
    {
      return Result.Failure(new Error("InvalidNoShowHistory", "Order history cannot be null"));
    }

    var noShowTimestamps = studentOrders
      .Where(order => order.Status == OrderStatus.NoShow)
      .Select(order => order.GetNoShowTimestamp());

    return EnsureStudentCanPlaceOrder(noShowTimestamps, timeProvider);
  }
}
