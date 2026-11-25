namespace dotnet_campus_canteen.Features.Students.UpdateStudentLastName;

public record UpdateStudentLastNameCommand(Guid Id, string LastName);
