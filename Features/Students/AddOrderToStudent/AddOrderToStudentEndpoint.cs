using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.AddOrderToStudent;

public class AddOrderToStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/orders", Handle);
  }

  private static async Task<Results<Ok<AddOrderToStudentResponse>, NotFound<string>, BadRequest<string>>> Handle(
      Guid id,
      AddOrderToStudentRequest request,
      IStudentRepository repo,
      ILogger<AddOrderToStudentEndpoint> logger
      )
  {
    logger.LogInformation("Adding Order {OrderId} to Student {StudentId}", request.OrderId, id);

    var student = await repo.GetByIdAsync(id);
    if (student is null)
    {
      logger.LogWarning("Student with ID {Id} not found", id);
      return TypedResults.NotFound($"Student with ID {id} not found");
    }

    var added = student.AddOrder(request.OrderId);
    if (!added)
    {
      logger.LogWarning("Order {OrderId} is already in Student {StudentId}", request.OrderId, id);
      return TypedResults.BadRequest($"Order {request.OrderId} is already in Student {id}");
    }

    var updateRepoResult = await repo.UpdateAsync(student);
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
