using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.UpdateStudent;

public class UpdateStudentHandler : ICommandHandler<UpdateStudentCommand, UpdateStudentResponse>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<UpdateStudentHandler> _logger;

  public UpdateStudentHandler(IStudentRepository repo, ILogger<UpdateStudentHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateStudentResponse>> HandleAsync(UpdateStudentCommand command)
  {
    _logger.LogInformation("Updating Student with ID {Id}", command.Id);
    var student = await _repo.GetByIdAsync(command.Id);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.Id} was not found");
      _logger.LogWarning("Student with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<UpdateStudentResponse>(error);
    }

    var firstNameResult = student.SetFirstName(command.FirstName);
    if (firstNameResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Student with ID {Id} due to validation error: {Message}", command.Id, firstNameResult.Error!.Message);
      return Result.Failure<UpdateStudentResponse>(firstNameResult.Error!);
    }
    var lastNameResult = student.SetLastName(command.LastName);
    if (lastNameResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Student with ID {Id} due to validation error: {Message}", command.Id, lastNameResult.Error!.Message);
      return Result.Failure<UpdateStudentResponse>(lastNameResult.Error!);
    }
    var phoneResult = student.SetPhoneNumber(command.PhoneNumber);
    if (phoneResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Student with ID {Id} due to validation error: {Message}", command.Id, phoneResult.Error!.Message);
      return Result.Failure<UpdateStudentResponse>(phoneResult.Error!);
    }

    var updateResult = await _repo.UpdateAsync(student);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Student with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<UpdateStudentResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully updated Student with ID {Id}", command.Id);
    return Result.Success(new UpdateStudentResponse(student.Id, student.FirstName, student.LastName, student.PhoneNumber));
  }
}
