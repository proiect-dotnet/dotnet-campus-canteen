namespace dotnet_campus_canteen.Domain.Common;

public class Result
{
  public bool IsSuccess { get; }

  public bool IsFailure => !IsSuccess;

  public Error? Error { get; }

  protected Result(bool isSuccess, Error? error)
  {
    if (isSuccess && error != null)
    {
      throw new InvalidOperationException("Success result cannot have an error.");
    }

    if (!isSuccess && error == null)
    {
      throw new InvalidOperationException("Failure result must have an error.");
    }

    IsSuccess = isSuccess;
    Error = error;
  }

  public static Result Success() => new(true, null);

  public static Result Failure(Error error) => new(false, error);

  public static Result<T> Success<T>(T value) => Result<T>.Success(value);

  public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);

  public static implicit operator Result(Error error) => Failure(error);
}
