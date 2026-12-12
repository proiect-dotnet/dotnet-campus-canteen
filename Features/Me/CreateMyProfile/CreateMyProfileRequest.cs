using dotnet_campus_canteen.Domain.Allergens;

namespace dotnet_campus_canteen.Features.Me.CreateMyProfile;

/// <summary>FirstName/LastName are used only when the token does not carry them.</summary>
public record CreateMyProfileRequest(
    string PhoneNumber,
    IReadOnlyCollection<Allergen>? Allergies = null,
    string? FirstName = null,
    string? LastName = null,
    IReadOnlyCollection<string>? CustomAllergies = null);
