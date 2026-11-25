using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Students.AddOrderToStudent;

public class AddOrderToStudentHandler : ICommandHandler<AddOrderToStudentCommand, AddOrderToStudentResponse>
{
  private readonly IStudentRepository _studentRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly ILogger<AddOrderToStudentHandler> _logger;

  public AddOrderToStudentHandler(IStudentRepository studentRepo, IOrderRepository orderRepo, ILogger<AddOrderToStudentHandler> logger)
  {
    _studentRepo = studentRepo;
    _orderRepo = orderRepo;
    _logger = logger;
  }

  public async Task<Result<AddOrderToStudentResponse>> HandleAsync(AddOrderToStudentCommand command)
  {
    _logger.LogInformation("Adding Order {OrderId} to Student {StudentId}", command.OrderId, command.StudentId);
    var student = await _studentRepo.GetByIdAsync(command.StudentId);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.StudentId} not found");
      _logger.LogWarning("Student with ID {Id} not found: {Message}", command.StudentId, error.Message);
      return Result.Failure<AddOrderToStudentResponse>(error);
    }

    var order = await _orderRepo.GetByIdAsync(command.OrderId);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.OrderId} not found");
      _logger.LogWarning("Order with ID {OrderId} not found: {Message}", command.OrderId, error.Message);
      return Result.Failure<AddOrderToStudentResponse>(error);
    }

    if (!student.AddOrder(command.OrderId))
    {
      var error = new Error("DuplicateOrder", $"Order {command.OrderId} is already in Student {command.StudentId}");
      _logger.LogWarning("Order {OrderId} is already in Student {StudentId}: {Message}", command.OrderId, command.StudentId, error.Message);
      return Result.Failure<AddOrderToStudentResponse>(error);
    }

    var updateResult = await _studentRepo.UpdateAsync(student);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Student with ID {Id} in database: {Message}", command.StudentId, updateResult.Error!.Message);
      return Result.Failure<AddOrderToStudentResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully added Order {OrderId} to Student {StudentId}", command.OrderId, command.StudentId);
    return Result.Success(new AddOrderToStudentResponse(command.StudentId, command.OrderId));
  }
}
