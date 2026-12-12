namespace dotnet_campus_canteen.Domain.Common;

public interface IUnitOfWork
{
  Task<Result<T>> ExecuteAsync<T>(Func<Task<Result<T>>> operation);
}
