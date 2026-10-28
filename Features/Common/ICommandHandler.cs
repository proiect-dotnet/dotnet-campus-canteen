using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Features.Common;

public interface ICommandHandler<in TCommand>
{
  Task<Result> HandleAsync(TCommand command);
}
