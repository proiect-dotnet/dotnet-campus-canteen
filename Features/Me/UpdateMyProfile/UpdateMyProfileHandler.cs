using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Me.UpdateMyProfile;

public class UpdateMyProfileHandler : ICommandHandler<UpdateMyProfileCommand, UpdateMyProfileResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly ILogger<UpdateMyProfileHandler> _logger;

  public UpdateMyProfileHandler(
    IStudentAccountRepository accountRepo,
    IStudentRepository studentRepo,
    ILogger<UpdateMyProfileHandler> logger)
  {
    _accountRepo = accountRepo;
    _studentRepo = studentRepo;
    _logger = logger;
  }

  public async Task<Result<UpdateMyProfileResponse>> HandleAsync(UpdateMyProfileCommand command)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(command.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot update profile: {Message}", studentId.Error!.Message);
      return Result.Failure<UpdateMyProfileResponse>(studentId.Error!);
    }

    var student = await _studentRepo.GetByIdAsync(studentId.Value);
    if (student is null)
    {
      return Result.Failure<UpdateMyProfileResponse>(
        new Error("StudentNotFound", $"Student with ID {studentId.Value} was not found"));
    }

    if (command.PhoneNumber is not null)
    {
      var phoneResult = student.SetPhoneNumber(command.PhoneNumber.Trim());
      if (phoneResult.IsFailure)
      {
        return Result.Failure<UpdateMyProfileResponse>(phoneResult.Error!);
      }
    }

    if (command.Allergies is not null)
    {
      var allergyResult = student.SetAllergies(command.Allergies);
      if (allergyResult.IsFailure)
      {
        return Result.Failure<UpdateMyProfileResponse>(allergyResult.Error!);
      }
    }

    if (command.CustomAllergies is not null)
    {
      var customResult = student.SetCustomAllergies(command.CustomAllergies);
      if (customResult.IsFailure)
      {
        return Result.Failure<UpdateMyProfileResponse>(customResult.Error!);
      }
    }

    var updateResult = await _studentRepo.UpdateAsync(student);
    if (updateResult.IsFailure)
    {
      return Result.Failure<UpdateMyProfileResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Updated profile for Student {StudentId}", student.Id);
    return Result.Success(new UpdateMyProfileResponse(
      student.Id,
      student.PhoneNumber,
      student.Allergies,
      student.CustomAllergies));
  }
}
