namespace dotnet_campus_canteen.Features.Students.UpdateStudent;

public record UpdateStudentCommand(Guid Id, string FirstName, string LastName, string PhoneNumber);
