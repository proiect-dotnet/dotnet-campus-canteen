using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentLastName;

public class UpdateStudentLastNameHandler : ICommandHandler<UpdateStudentLastNameCommand, UpdateStudentLastNameResponse>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<UpdateStudentLastNameHandler> _logger;

  public UpdateStudentLastNameHandler(IStudentRepository repo, ILogger<UpdateStudentLastNameHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateStudentLastNameResponse>> HandleAsync(UpdateStudentLastNameCommand command)
  {
    _logger.LogInformation("Updating LastName for Student with ID {Id}", command.Id);
    var student = await _repo.GetByIdAsync(command.Id);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.Id} was not found");
      _logger.LogWarning("Student with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<UpdateStudentLastNameResponse>(error);
    }
    var result = student.SetLastName(command.LastName);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to update LastName for Student with ID {Id} due to validation error: {Message}", command.Id, result.Error!.Message);
      return Result.Failure<UpdateStudentLastNameResponse>(result.Error!);
    }
    var updateResult = await _repo.UpdateAsync(student);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update LastName for Student with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<UpdateStudentLastNameResponse>(updateResult.Error!);
    }
    _logger.LogInformation("Successfully updated LastName for Student with ID {Id}", command.Id);
    return Result.Success(new UpdateStudentLastNameResponse(student.Id, student.LastName));
  }
}
