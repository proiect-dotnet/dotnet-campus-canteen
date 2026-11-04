using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.AddOrderToStudent;

public class AddOrderToStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/orders", Handle);
  }

  private static async Task<Results<Ok<AddOrderToStudentResponse>, NotFound<string>, Conflict<string>, BadRequest<string>>> Handle(
      Guid id,
      AddOrderToStudentRequest request,
      IStudentRepository studentRepo,
      IOrderRepository orderRepo,
      ILogger<AddOrderToStudentEndpoint> logger
      )
  {
    logger.LogInformation("Adding Order {OrderId} to Student {StudentId}", request.OrderId, id);

    var student = await studentRepo.GetByIdAsync(id);
    if (student is null)
    {
      var message = $"Student with ID {id} not found";
      logger.LogWarning("Student with ID {Id} not found: {Message}", id, message);
      return TypedResults.NotFound(message);
    }

    var order = await orderRepo.GetByIdAsync(request.OrderId);
    if (order is null)
    {
      var message = $"Order with ID {request.OrderId} not found";
      logger.LogWarning("Order with ID {OrderId} not found: {Message}", request.OrderId, message);
      return TypedResults.NotFound(message);
    }

    var added = student.AddOrder(request.OrderId);
    if (!added)
    {
      var message = $"Order {request.OrderId} is already in Student {id}";
      logger.LogWarning("Order {OrderId} is already in Student {StudentId}: {Message}", request.OrderId, id, message);
      return TypedResults.Conflict(message);
    }

    var updateRepoResult = await studentRepo.UpdateAsync(student);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update Student with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully added Order {OrderId} to Student {StudentId}", request.OrderId, id);
    var response = new AddOrderToStudentResponse(id, request.OrderId);
    return TypedResults.Ok(response);
  }
}
