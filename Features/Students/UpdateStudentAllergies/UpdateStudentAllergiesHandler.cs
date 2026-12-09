using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentAllergies;

public class UpdateStudentAllergiesHandler : ICommandHandler<UpdateStudentAllergiesCommand, UpdateStudentAllergiesResponse>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<UpdateStudentAllergiesHandler> _logger;

  public UpdateStudentAllergiesHandler(IStudentRepository repo, ILogger<UpdateStudentAllergiesHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateStudentAllergiesResponse>> HandleAsync(UpdateStudentAllergiesCommand command)
  {
    _logger.LogInformation("Updating Allergies for Student with ID {Id}", command.Id);
    var student = await _repo.GetByIdAsync(command.Id);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.Id} was not found");
      _logger.LogWarning("Student with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<UpdateStudentAllergiesResponse>(error);
    }

    var result = student.SetAllergies(command.Allergies);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to update Allergies for Student with ID {Id} due to validation error: {Message}", command.Id, result.Error!.Message);
      return Result.Failure<UpdateStudentAllergiesResponse>(result.Error!);
    }

    if (command.CustomAllergies is not null)
    {
      var customResult = student.SetCustomAllergies(command.CustomAllergies);
      if (customResult.IsFailure)
      {
        _logger.LogWarning("Failed to update CustomAllergies for Student with ID {Id} due to validation error: {Message}", command.Id, customResult.Error!.Message);
        return Result.Failure<UpdateStudentAllergiesResponse>(customResult.Error!);
      }
    }

    var updateResult = await _repo.UpdateAsync(student);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Allergies for Student with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<UpdateStudentAllergiesResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully updated Allergies for Student with ID {Id}", command.Id);
    return Result.Success(new UpdateStudentAllergiesResponse(student.Id, student.Allergies, student.CustomAllergies));
  }
}
