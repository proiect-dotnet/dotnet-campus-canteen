using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.TestDoubles;

/// <summary>
/// A trivial <see cref="IOptionsSnapshot{T}"/> for unit tests. The handlers switched from
/// IOptions&lt;T&gt; to IOptionsSnapshot&lt;T&gt; so a runtime override written via the admin
/// settings endpoint takes effect without a restart; in unit tests we just wrap a fixed value.
/// </summary>
public sealed class TestOptionsSnapshot<T> : IOptionsSnapshot<T> where T : class
{
  private readonly T _value;

  public TestOptionsSnapshot(T value) => _value = value;

  public T Value => _value;

  public T Get(string? name) => _value;

  public static TestOptionsSnapshot<T> Create(T value) => new(value);
}
