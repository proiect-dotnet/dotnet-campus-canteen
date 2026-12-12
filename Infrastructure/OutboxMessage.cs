namespace dotnet_campus_canteen.Infrastructure;

/// <summary>
/// Persistence type for the transactional outbox. A row is written in the same
/// SaveChanges/transaction as the aggregate change that raised the domain event, so the
/// event is durable even if the process crashes before it is dispatched. The background
/// relay (Wave 4) reads unprocessed, due rows and pushes them.
/// </summary>
public class OutboxMessage
{
  public Guid Id { get; set; }
  public string Type { get; set; } = string.Empty;
  public string Payload { get; set; } = string.Empty;
  public DateTimeOffset OccurredAt { get; set; }
  public DateTimeOffset? ProcessedAt { get; set; }
  public int Attempts { get; set; }
  public string? LastError { get; set; }
  public DateTimeOffset? NextAttemptAt { get; set; }
}
