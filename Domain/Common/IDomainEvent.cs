namespace dotnet_campus_canteen.Domain.Common;

/// <summary>
/// Marker interface for domain events raised by an <see cref="AggregateRoot"/>.
/// <see cref="OccurredAt"/> is nullable: the outbox stamps it at drain time, except
/// where the transition already knows the time (then it is set when the event is raised).
/// </summary>
public interface IDomainEvent
{
  DateTimeOffset? OccurredAt { get; }
}
