using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Features.Common;

public interface IQueryHandler<in TQuery, TResponse>
{
  Task<Result<TResponse>> HandleAsync(TQuery query);
}
