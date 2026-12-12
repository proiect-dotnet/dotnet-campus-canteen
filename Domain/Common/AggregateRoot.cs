namespace dotnet_campus_canteen.Domain.Common;

/// <summary>
/// Base class for aggregate roots that record <see cref="IDomainEvent"/>s as they
/// change state. Events accumulate on the aggregate and are drained by the outbox on
/// a successful commit, then cleared via <see cref="ClearDomainEvents"/>.
/// </summary>
public abstract class AggregateRoot
{
  private readonly List<IDomainEvent> _domainEvents = new();

  public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

  protected void Raise(IDomainEvent e) => _domainEvents.Add(e);

  public void ClearDomainEvents() => _domainEvents.Clear();
}
