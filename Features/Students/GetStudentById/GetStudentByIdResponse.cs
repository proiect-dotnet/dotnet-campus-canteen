using dotnet_campus_canteen.Domain.Allergens;

namespace dotnet_campus_canteen.Features.Students.GetStudentById;

public record class GetStudentByIdResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string PhoneNumber,
    List<Guid> OrderHistory,
    IReadOnlyCollection<Allergen>? Allergies = null,
    IReadOnlyCollection<string>? CustomAllergies = null);
