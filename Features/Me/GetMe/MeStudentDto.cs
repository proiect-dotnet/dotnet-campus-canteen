using dotnet_campus_canteen.Domain.Allergens;

namespace dotnet_campus_canteen.Features.Me.GetMe;

public record MeStudentDto(
    Guid Id,
    string FirstName,
    string LastName,
    string PhoneNumber,
    IReadOnlyCollection<Allergen> Allergies,
    IReadOnlyCollection<string>? CustomAllergies = null);
