namespace dotnet_campus_canteen.Features.Students.RemoveOrderFromStudent;

public record RemoveOrderFromStudentCommand(Guid StudentId, Guid OrderId);
