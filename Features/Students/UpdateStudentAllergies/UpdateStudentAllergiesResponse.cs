using dotnet_campus_canteen.Domain.Allergens;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentAllergies;

public record class UpdateStudentAllergiesResponse(
    Guid Id,
    IReadOnlyCollection<Allergen> Allergies,
    IReadOnlyCollection<string>? CustomAllergies = null);
