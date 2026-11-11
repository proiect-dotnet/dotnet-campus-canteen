using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentPhoneNumber;

public class UpdateStudentPhoneNumberHandler : ICommandHandler<UpdateStudentPhoneNumberCommand, UpdateStudentPhoneNumberResponse>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<UpdateStudentPhoneNumberHandler> _logger;

  public UpdateStudentPhoneNumberHandler(IStudentRepository repo, ILogger<UpdateStudentPhoneNumberHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateStudentPhoneNumberResponse>> HandleAsync(UpdateStudentPhoneNumberCommand command)
  {
    _logger.LogInformation("Updating PhoneNumber for Student with ID {Id}", command.Id);
    var student = await _repo.GetByIdAsync(command.Id);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.Id} was not found");
      _logger.LogWarning("Student with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<UpdateStudentPhoneNumberResponse>(error);
    }
    var result = student.SetPhoneNumber(command.PhoneNumber);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to update PhoneNumber for Student with ID {Id} due to validation error: {Message}", command.Id, result.Error!.Message);
      return Result.Failure<UpdateStudentPhoneNumberResponse>(result.Error!);
    }
    var updateResult = await _repo.UpdateAsync(student);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update PhoneNumber for Student with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<UpdateStudentPhoneNumberResponse>(updateResult.Error!);
    }
    _logger.LogInformation("Successfully updated PhoneNumber for Student with ID {Id}", command.Id);
    return Result.Success(new UpdateStudentPhoneNumberResponse(student.Id, student.PhoneNumber));
  }
}
