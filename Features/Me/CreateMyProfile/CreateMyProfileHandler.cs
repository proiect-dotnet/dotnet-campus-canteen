using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Students.CreateStudent;

namespace dotnet_campus_canteen.Features.Me.CreateMyProfile;

public class CreateMyProfileHandler : ICommandHandler<CreateMyProfileCommand, CreateMyProfileResponse>
{
  private readonly IStudentAccountRepository _accountRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly ICommandHandler<CreateStudentCommand, CreateStudentResponse> _createStudent;
  private readonly ILogger<CreateMyProfileHandler> _logger;
  private readonly IUnitOfWork? _unitOfWork;

  public CreateMyProfileHandler(
      IStudentAccountRepository accountRepo,
      IStudentRepository studentRepo,
      ICommandHandler<CreateStudentCommand, CreateStudentResponse> createStudent,
      ILogger<CreateMyProfileHandler> logger,
      IUnitOfWork? unitOfWork = null)
  {
    _accountRepo = accountRepo;
    _studentRepo = studentRepo;
    _createStudent = createStudent;
    _logger = logger;
    _unitOfWork = unitOfWork;
  }

  public async Task<Result<CreateMyProfileResponse>> HandleAsync(CreateMyProfileCommand command)
  {
    _logger.LogInformation("Creating student profile for the current account");
    if (string.IsNullOrWhiteSpace(command.UserId))
    {
      var invalid = new Error("InvalidUserId", "The account identifier is missing");
      _logger.LogWarning("Cannot create student profile: {Message}", invalid.Message);
      return Result.Failure<CreateMyProfileResponse>(invalid);
    }

    if (await _accountRepo.GetByUserIdAsync(command.UserId) is not null)
    {
      var duplicate = new Error("StudentAccountAlreadyExists", "This account already has a student profile");
      _logger.LogWarning("Cannot create student profile: {Message}", duplicate.Message);
      return Result.Failure<CreateMyProfileResponse>(duplicate);
    }

    if (_unitOfWork is not null)
    {
      return await _unitOfWork.ExecuteAsync(() => CreateAndLinkAsync(command));
    }

    return await CreateAndLinkAsync(command);
  }

  private async Task<Result<CreateMyProfileResponse>> CreateAndLinkAsync(CreateMyProfileCommand command)
  {
    var created = await _createStudent.HandleAsync(
      new CreateStudentCommand(command.FirstName, command.LastName, command.PhoneNumber, command.Allergies, command.CustomAllergies));
    if (created.IsFailure)
    {
      _logger.LogWarning("Failed to create student profile: {Message}", created.Error!.Message);
      return Result.Failure<CreateMyProfileResponse>(created.Error!);
    }

    var accountResult = StudentAccount.Create(command.UserId, created.Value.Id);
    var linkResult = accountResult.IsSuccess ? await _accountRepo.AddAsync(accountResult.Value) : Result.Failure(accountResult.Error!);
    if (linkResult.IsFailure)
    {
      // Do not leave an orphan student behind when the link cannot be stored.
      await _studentRepo.DeleteAsync(created.Value.Id);
      _logger.LogWarning("Failed to link student {StudentId} to the current account: {Message}", created.Value.Id, linkResult.Error!.Message);
      return Result.Failure<CreateMyProfileResponse>(linkResult.Error!);
    }

    _logger.LogInformation("Successfully created student profile {StudentId} for the current account", created.Value.Id);
    return Result.Success(new CreateMyProfileResponse(created.Value.Id));
  }
}
