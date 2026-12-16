using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using FluentAssertions;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using DomainResult = dotnet_campus_canteen.Domain.Common.Result;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

/// <summary>
/// Encodes the full order status-transition whitelist as a table and asserts, over every
/// (fromStatus, transition) pair, that the domain succeeds exactly for the whitelisted
/// source states and fails (with "InvalidOrderStatusTransition") everywhere else. This pins
/// the payment gate added in Wave 1 Task 1.1 alongside the existing kitchen transitions.
/// </summary>
public class OrderTransitionTablePropertyTests
{
    private static readonly DateTimeOffset ConfirmedAt = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    // The transitions under test, keyed by name, each as a function that invokes the domain
    // method on an order already placed in the given source status.
    private static readonly IReadOnlyDictionary<string, Func<Order, DomainResult>> Transitions =
        new Dictionary<string, Func<Order, DomainResult>>
        {
            ["ConfirmPayment"] = o => o.ConfirmPayment(),
            ["Confirm"] = o => o.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14)),
            ["MarkCooking"] = o => o.MarkCooking(),
            ["MarkAlmostReady"] = o => o.MarkAlmostReady(),
            ["MarkReady"] = o => o.MarkReady(),
            ["Cancel"] = o => o.Cancel(),
            ["MarkPickedUp"] = o => o.MarkPickedUp(),
            ["MarkNoShow"] = o => o.MarkNoShow(),
        };

    // The source states from which each transition is allowed to succeed.
    private static readonly IReadOnlyDictionary<string, HashSet<OrderStatus>> AllowedFrom =
        new Dictionary<string, HashSet<OrderStatus>>
        {
            ["ConfirmPayment"] = [OrderStatus.AwaitingPayment],
            ["Confirm"] = [OrderStatus.Placed],
            ["MarkCooking"] = [OrderStatus.Placed],
            ["MarkAlmostReady"] = [OrderStatus.Cooking],
            ["MarkReady"] = [OrderStatus.Cooking, OrderStatus.AlmostReady],
            ["Cancel"] = [OrderStatus.AwaitingPayment, OrderStatus.Placed],
            ["MarkPickedUp"] = [OrderStatus.Placed, OrderStatus.Cooking, OrderStatus.AlmostReady, OrderStatus.Ready],
            ["MarkNoShow"] = [OrderStatus.Placed, OrderStatus.Cooking, OrderStatus.AlmostReady, OrderStatus.Ready],
        };

    private static readonly OrderStatus[] AllStatuses = Enum.GetValues<OrderStatus>();

    // Builds a fresh order already in the requested status, driving it through the production
    // transitions so the setup itself exercises the real state machine. Terminal states
    // (Cancelled, PickedUp, NoShow) are reached from Placed.
    private static Order OrderInStatus(OrderStatus status)
    {
        var card = NewOrder(PaymentMethod.Card);
        var cash = NewOrder(PaymentMethod.Cash);

        switch (status)
        {
            case OrderStatus.AwaitingPayment:
                return card;
            case OrderStatus.Placed:
                return cash;
            case OrderStatus.Cooking:
                cash.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));
                return cash;
            case OrderStatus.AlmostReady:
                cash.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));
                cash.MarkAlmostReady();
                return cash;
            case OrderStatus.Ready:
                cash.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));
                cash.MarkReady();
                return cash;
            case OrderStatus.Cancelled:
                cash.Cancel();
                return cash;
            case OrderStatus.PickedUp:
                cash.MarkPickedUp();
                return cash;
            case OrderStatus.NoShow:
                cash.MarkNoShow();
                return cash;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Unhandled status in test setup");
        }
    }

    private static Order NewOrder(PaymentMethod method)
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.RON)).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;
        return Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line], method).Value;
    }

    private static Arbitrary<(string Transition, OrderStatus From)> CaseArb() =>
        Gen.Elements(Transitions.Keys.ToArray())
            .SelectMany(transition => Gen.Elements(AllStatuses).Select(from => (transition, from)))
            .ToArbitrary();

    [Property]
    public Property Transition_succeeds_only_from_whitelisted_source_states()
    {
        return Prop.ForAll(CaseArb(), testCase =>
        {
            var (transitionName, fromStatus) = testCase;

            // Build the order in the source status first, then assert it actually reached it,
            // so a setup bug can't silently weaken the property.
            var order = OrderInStatus(fromStatus);
            order.Status.Should().Be(fromStatus);

            var result = Transitions[transitionName](order);

            var shouldSucceed = AllowedFrom[transitionName].Contains(fromStatus);
            if (shouldSucceed)
            {
                result.IsSuccess.Should().BeTrue(
                    $"{transitionName} must be allowed from {fromStatus}");
            }
            else
            {
                result.IsFailure.Should().BeTrue(
                    $"{transitionName} must be rejected from {fromStatus}");
                result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
            }

            return true;
        });
    }
}
