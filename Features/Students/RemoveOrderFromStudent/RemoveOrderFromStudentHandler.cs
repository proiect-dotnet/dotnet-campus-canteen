using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.RemoveOrderFromStudent;

public class RemoveOrderFromStudentHandler : ICommandHandler<RemoveOrderFromStudentCommand>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<RemoveOrderFromStudentHandler> _logger;

  public RemoveOrderFromStudentHandler(IStudentRepository repo, ILogger<RemoveOrderFromStudentHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result> HandleAsync(RemoveOrderFromStudentCommand command)
  {
    _logger.LogInformation("Removing Order {OrderId} from Student {StudentId}", command.OrderId, command.StudentId);
    var student = await _repo.GetByIdAsync(command.StudentId);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.StudentId} not found");
      _logger.LogWarning("Student with ID {Id} not found: {Message}", command.StudentId, error.Message);
      return Result.Failure(error);
    }

    if (!student.RemoveOrder(command.OrderId))
    {
      var error = new Error("OrderNotFound", $"Order {command.OrderId} not found in Student {command.StudentId}");
      _logger.LogWarning("Order {OrderId} not found in Student {StudentId}: {Message}", command.OrderId, command.StudentId, error.Message);
      return Result.Failure(error);
    }

    var updateResult = await _repo.UpdateAsync(student);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Student with ID {Id} in database: {Message}", command.StudentId, updateResult.Error!.Message);
      return Result.Failure(updateResult.Error!);
    }

    _logger.LogInformation("Successfully removed Order {OrderId} from Student {StudentId}", command.OrderId, command.StudentId);
    return Result.Success();
  }
}
