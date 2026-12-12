using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Orders.Events;
using dotnet_campus_canteen.Domain.ReadyTimes;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

/// <summary>
/// Property: for any random sequence of transition attempts applied to an order, the number
/// of raised <see cref="OrderStatusChanged"/> events equals the number of SUCCESSFUL
/// transitions, and each raised event's <c>Status</c> equals the order's status right after
/// the transition that raised it.
/// The generator is a random <see cref="int"/> array (FsCheck's built-in arbitrary); each
/// value is mapped onto one of the seven transition kinds, keeping the generator trivial.
/// </summary>
public class OrderDomainEventsPropertyTests
{
    private enum TransitionKind
    {
        MarkCooking,
        Confirm,
        MarkAlmostReady,
        MarkReady,
        Cancel,
        MarkPickedUp,
        MarkNoShow
    }

    private static readonly TransitionKind[] Kinds = Enum.GetValues<TransitionKind>();
    private static readonly DateTimeOffset ConfirmedAt = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    private static Order NewPlacedOrder()
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.EUR)).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;
        return Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;
    }

    private static bool Apply(Order order, TransitionKind kind) => kind switch
    {
        TransitionKind.MarkCooking => order.MarkCooking().IsSuccess,
        TransitionKind.Confirm => order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14)).IsSuccess,
        TransitionKind.MarkAlmostReady => order.MarkAlmostReady().IsSuccess,
        TransitionKind.MarkReady => order.MarkReady().IsSuccess,
        TransitionKind.Cancel => order.Cancel().IsSuccess,
        TransitionKind.MarkPickedUp => order.MarkPickedUp().IsSuccess,
        TransitionKind.MarkNoShow => order.MarkNoShow().IsSuccess,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    [Property]
    public bool RaisedEventCount_Equals_SuccessfulTransitionCount_And_StatusesMatch(int[] seeds)
    {
        var order = NewPlacedOrder();
        var expectedStatuses = new List<OrderStatus>();

        foreach (var seed in seeds)
        {
            var kind = Kinds[((seed % Kinds.Length) + Kinds.Length) % Kinds.Length];
            if (Apply(order, kind))
            {
                expectedStatuses.Add(order.Status);
            }
        }

        var raisedStatuses = order.DomainEvents
            .OfType<OrderStatusChanged>()
            .Select(e => e.Status)
            .ToList();

        return raisedStatuses.SequenceEqual(expectedStatuses);
    }
}
