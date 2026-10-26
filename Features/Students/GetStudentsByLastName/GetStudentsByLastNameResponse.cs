namespace dotnet_campus_canteen.Features.Students.GetStudentsByLastName;

public record class GetStudentsByLastNameResponse(Guid Id, string FirstName, string LastName, string PhoneNumber, List<Guid> OrderHistory);
