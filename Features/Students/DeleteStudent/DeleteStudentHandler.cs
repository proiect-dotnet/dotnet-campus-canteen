using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.DeleteStudent;

public class DeleteStudentHandler : ICommandHandler<DeleteStudentCommand>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<DeleteStudentHandler> _logger;

  public DeleteStudentHandler(IStudentRepository repo, ILogger<DeleteStudentHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result> HandleAsync(DeleteStudentCommand command)
  {
    _logger.LogInformation("Deleting Student with ID {Id}", command.Id);
    var deleteResult = await _repo.DeleteAsync(command.Id);
    if (deleteResult.IsFailure)
    {
      _logger.LogWarning("Failed to delete Student with ID {Id}: {Message}", command.Id, deleteResult.Error!.Message);
      return Result.Failure(deleteResult.Error!);
    }

    _logger.LogInformation("Successfully deleted Student with ID {Id}", command.Id);
    return Result.Success();
  }
}
