using dotnet_campus_canteen.Infrastructure.Messaging;

namespace dotnet_campus_canteen.Tests.TestDoubles;

/// <summary>
/// Hand-written fake <see cref="IEventBusPublisher"/>. Each call consumes the next outcome
/// from <see cref="Outcomes"/> (true = succeed, false = throw); once the queue is empty it
/// falls back to <see cref="DefaultSucceeds"/>. Records every published (type, payload) pair.
/// </summary>
public sealed class FakeEventBusPublisher : IEventBusPublisher
{
  private readonly Queue<bool> _outcomes;

  public FakeEventBusPublisher(IEnumerable<bool>? outcomes = null)
  {
    _outcomes = new Queue<bool>(outcomes ?? []);
  }

  /// <summary>Outcome used when the scripted queue is empty.</summary>
  public bool DefaultSucceeds { get; set; } = true;

  /// <summary>Exception message thrown on a failed publish.</summary>
  public string FailureMessage { get; set; } = "publish failed";

  public List<(string Type, string Payload)> Published { get; } = new();

  public int PublishCount { get; private set; }

  public Task PublishAsync(string type, string payload, CancellationToken cancellationToken)
  {
    PublishCount++;
    var succeeds = _outcomes.Count > 0 ? _outcomes.Dequeue() : DefaultSucceeds;
    if (!succeeds)
    {
      throw new InvalidOperationException(FailureMessage);
    }

    Published.Add((type, payload));
    return Task.CompletedTask;
  }
}
