using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.CreateStudent;

public class CreateStudentHandler : ICommandHandler<CreateStudentCommand, CreateStudentResponse>
{
  private readonly IStudentRepository _repo;
  private readonly ILogger<CreateStudentHandler> _logger;

  public CreateStudentHandler(IStudentRepository repo, ILogger<CreateStudentHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<CreateStudentResponse>> HandleAsync(CreateStudentCommand command)
  {
    _logger.LogInformation("Creating new Student with Name: {FirstName} {LastName}", command.FirstName, command.LastName);
    var newId = Guid.NewGuid();
    var result = Student.Create(newId, command.FirstName, command.LastName, command.PhoneNumber, command.Allergies, command.CustomAllergies);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to create Student with Name {FirstName} {LastName} due to validation error: {Message}", command.FirstName, command.LastName, result.Error!.Message);
      return Result.Failure<CreateStudentResponse>(result.Error!);
    }

    var student = result.Value;
    var addResult = await _repo.AddAsync(student);
    if (addResult.IsFailure)
    {
      _logger.LogWarning("Failed to create Student with Name {FirstName} {LastName}: {Message}", command.FirstName, command.LastName, addResult.Error!.Message);
      return Result.Failure<CreateStudentResponse>(addResult.Error!);
    }

    _logger.LogInformation("Successfully created Student with ID {Id} and Name {FirstName} {LastName}", student.Id, student.FirstName, student.LastName);
    return Result.Success(new CreateStudentResponse(newId));
  }
}
