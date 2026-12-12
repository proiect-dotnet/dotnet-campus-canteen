using dotnet_campus_canteen.Domain.Allergens;

namespace dotnet_campus_canteen.Features.Me.CreateMyProfile;

public record CreateMyProfileCommand(
    string UserId,
    string FirstName,
    string LastName,
    string PhoneNumber,
    IReadOnlyCollection<Allergen>? Allergies,
    IReadOnlyCollection<string>? CustomAllergies = null);
