namespace dotnet_campus_canteen.Features.Students.AddOrderToStudent;

public record AddOrderToStudentCommand(Guid StudentId, Guid OrderId);
