namespace dotnet_campus_canteen.Features.Students.GetStudentByPhoneNumber;

public record class GetStudentByPhoneNumberResponse(Guid Id, string FirstName, string LastName, string PhoneNumber, List<Guid> OrderHistory);
