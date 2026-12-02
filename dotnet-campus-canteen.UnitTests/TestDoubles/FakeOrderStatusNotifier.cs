using dotnet_campus_canteen.Features.Orders.Notifications;

namespace dotnet_campus_canteen.Tests.TestDoubles;

/// <summary>
/// Records every notification it receives so handler tests can assert that a
/// transition was (or was not) pushed. Set <see cref="ThrowOnNotify"/> to simulate
/// a transport failure and verify the handler swallows it.
/// </summary>
public sealed class FakeOrderStatusNotifier : IOrderStatusNotifier
{
    public List<OrderStatusChangedNotification> Notifications { get; } = [];

    public bool ThrowOnNotify { get; set; }

    public Task NotifyStatusChangedAsync(OrderStatusChangedNotification notification, CancellationToken cancellationToken = default)
    {
        if (ThrowOnNotify)
        {
            throw new InvalidOperationException("Simulated notifier transport failure.");
        }

        Notifications.Add(notification);
        return Task.CompletedTask;
    }
}
