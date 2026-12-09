using dotnet_campus_canteen.Domain.Allergens;

namespace dotnet_campus_canteen.Features.Me.UpdateMyProfile;

public record UpdateMyProfileRequest(
  string? PhoneNumber = null,
  IReadOnlyCollection<Allergen>? Allergies = null,
  IReadOnlyCollection<string>? CustomAllergies = null);

public record UpdateMyProfileCommand(
  string UserId,
  string? PhoneNumber,
  IReadOnlyCollection<Allergen>? Allergies,
  IReadOnlyCollection<string>? CustomAllergies);

public record UpdateMyProfileResponse(
  Guid StudentId,
  string PhoneNumber,
  IReadOnlyCollection<Allergen> Allergies,
  IReadOnlyCollection<string> CustomAllergies);
