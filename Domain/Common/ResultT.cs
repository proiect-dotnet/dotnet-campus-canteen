namespace dotnet_campus_canteen.Domain.Common;

public class Result<T> : Result
{
  private readonly T? _value;

  public T Value => IsSuccess
    ? _value!
    : throw new InvalidOperationException("Cannot access Value on a failure result.");

  private Result(bool isSuccess, T? value, Error? error)
    : base(isSuccess, error)
  {
    _value = value;
  }

  public static Result<T> Success(T value) => new(true, value, null);

  public new static Result<T> Failure(Error error) => new(false, default, error);

  public static implicit operator Result<T>(T value) => Success(value);

  public static implicit operator Result<T>(Error error) => Failure(error);
}
