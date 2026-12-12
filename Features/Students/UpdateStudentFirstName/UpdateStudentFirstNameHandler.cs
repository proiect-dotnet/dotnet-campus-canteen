using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentFirstName;

public class UpdateStudentFirstNameHandler : ICommandHandler<UpdateStudentFirstNameCommand, UpdateStudentFirstNameResponse>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<UpdateStudentFirstNameHandler> _logger;

  public UpdateStudentFirstNameHandler(IStudentRepository repo, ILogger<UpdateStudentFirstNameHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateStudentFirstNameResponse>> HandleAsync(UpdateStudentFirstNameCommand command)
  {
    _logger.LogInformation("Updating FirstName for Student with ID {Id}", command.Id);
    var student = await _repo.GetByIdAsync(command.Id);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.Id} was not found");
      _logger.LogWarning("Student with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<UpdateStudentFirstNameResponse>(error);
    }
    var result = student.SetFirstName(command.FirstName);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to update FirstName for Student with ID {Id} due to validation error: {Message}", command.Id, result.Error!.Message);
      return Result.Failure<UpdateStudentFirstNameResponse>(result.Error!);
    }
    var updateResult = await _repo.UpdateAsync(student);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update FirstName for Student with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<UpdateStudentFirstNameResponse>(updateResult.Error!);
    }
    _logger.LogInformation("Successfully updated FirstName for Student with ID {Id}", command.Id);
    return Result.Success(new UpdateStudentFirstNameResponse(student.Id, student.FirstName));
  }
}
