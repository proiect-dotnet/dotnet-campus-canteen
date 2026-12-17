using System.Text.RegularExpressions;
using FluentValidation;

namespace dotnet_campus_canteen.Features.Me.CreateMyProfile;

/// <summary>
/// INPUT-SHAPE validation for creating a student profile. The domain (`Student.ValidatePhoneNumber`)
/// only rejects a blank number; this adds format rules at the API edge so a client gets a clear
/// 400 for a malformed phone instead of persisting junk. Names are optional on the wire (they can
/// come from the token), so they are only length-bounded when present.
/// </summary>
public sealed partial class CreateMyProfileValidator : AbstractValidator<CreateMyProfileCommand>
{
  public const int MaxNameLength = 100;

  public CreateMyProfileValidator()
  {
    // Required check: always runs.
    RuleFor(c => c.PhoneNumber)
      .Must(p => !string.IsNullOrWhiteSpace(p))
      .WithMessage("Phone number is required.");

    // Format check: only when a non-blank value is present, so a blank value reports
    // the "required" message above rather than both.
    RuleFor(c => c.PhoneNumber)
      .Must(BeAPlausiblePhoneNumber)
      .When(c => !string.IsNullOrWhiteSpace(c.PhoneNumber))
      .WithMessage("Phone number must be 7-15 digits, optionally starting with '+'.");

    RuleFor(c => c.FirstName)
      .MaximumLength(MaxNameLength)
      .When(c => !string.IsNullOrEmpty(c.FirstName));

    RuleFor(c => c.LastName)
      .MaximumLength(MaxNameLength)
      .When(c => !string.IsNullOrEmpty(c.LastName));
  }

  // Accepts an optional leading '+' then 7-15 digits (E.164-ish, permissive on separators removed).
  internal static bool BeAPlausiblePhoneNumber(string phone)
  {
    var trimmed = phone.Trim();
    return PhoneRegex().IsMatch(trimmed);
  }

  [GeneratedRegex(@"^\+?\d{7,15}$")]
  private static partial Regex PhoneRegex();
}
