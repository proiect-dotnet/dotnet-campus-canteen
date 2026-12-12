using System.Security.Claims;

namespace dotnet_campus_canteen.Infrastructure.Notifications;

/// <summary>
/// Single source of truth for SignalR group naming and for resolving the caller's
/// student identity from their token. The hub (join side) and the notifier (send
/// side) must agree on these, so they both go through here.
/// </summary>
public static class OrderNotificationGroups
{
  /// <summary>The SignalR client method invoked when an order's status changes.</summary>
  public const string OrderStatusChangedMethod = "OrderStatusChanged";

  /// <summary>The group that receives a single student's order events.</summary>
  public static string ForStudent(string studentId) => $"student:{studentId}";

  /// <summary>
  /// Resolves the stable user identifier from the principal. Keycloak puts the
  /// subject in the <c>sub</c> claim; ASP.NET Core also maps it to
  /// <see cref="ClaimTypes.NameIdentifier"/>. Returns null when absent.
  /// </summary>
  public static string? ResolveStudentId(ClaimsPrincipal principal)
  {
    ArgumentNullException.ThrowIfNull(principal);

    return principal.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? principal.FindFirstValue("sub");
  }
}
