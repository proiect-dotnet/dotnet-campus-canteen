using dotnet_campus_canteen.Domain.Allergens;

namespace dotnet_campus_canteen.Features.Students.CreateStudent;

public record CreateStudentCommand(
    string FirstName,
    string LastName,
    string PhoneNumber,
    IReadOnlyCollection<Allergen>? Allergies = null,
    IReadOnlyCollection<string>? CustomAllergies = null);
