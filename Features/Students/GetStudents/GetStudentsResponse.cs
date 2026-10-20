namespace dotnet_campus_canteen.Features.Students.GetStudents;

public record class GetStudentsResponse(Guid Id, string FirstName, string LastName, string PhoneNumber, List<Guid> OrderHistory);
