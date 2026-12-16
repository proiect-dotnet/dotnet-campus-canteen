using dotnet_campus_canteen.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace dotnet_campus_canteen.Features.StockAlerts.Realtime;

/// <summary>
/// Push-only channel for stock alerts. Only kitchen staff and admins can connect (policy KitchenStaff):
/// a student connection is refused at the handshake, so students never receive stock events.
/// Separate from the order hub (/hubs/orders), which is unchanged.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.KitchenStaff)]
public sealed class StockAlertHub : Hub
{
  public const string Path = "/hubs/stock";
  public const string Group = "kitchen-stock";
  public const string StockAlertChangedMethod = "StockAlertChanged";

  public override async Task OnConnectedAsync()
  {
    await Groups.AddToGroupAsync(Context.ConnectionId, Group);
    await base.OnConnectedAsync();
  }
}

/// <summary>Sends alert changes to the connected kitchen staff.</summary>
public interface IStockAlertNotifier
{
  Task NotifyAsync(IReadOnlyList<StockAlertChangeDto> changes, CancellationToken cancellationToken = default);
}

public sealed class SignalRStockAlertNotifier : IStockAlertNotifier
{
  private readonly IHubContext<StockAlertHub> _hub;
  private readonly ILogger<SignalRStockAlertNotifier> _logger;

  public SignalRStockAlertNotifier(IHubContext<StockAlertHub> hub, ILogger<SignalRStockAlertNotifier> logger)
  {
    _hub = hub;
    _logger = logger;
  }

  public async Task NotifyAsync(IReadOnlyList<StockAlertChangeDto> changes, CancellationToken cancellationToken = default)
  {
    foreach (var change in changes)
    {
      try
      {
        await _hub.Clients.Group(StockAlertHub.Group).SendAsync(StockAlertHub.StockAlertChangedMethod, change, cancellationToken);
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        // A push failure must never break the check: the kitchen still sees the state via GET (polling fallback).
        _logger.LogWarning(ex, "Could not push stock alert for {Ingredient}: {Message}", change.Ingredient, ex.Message);
      }
    }
  }
}
