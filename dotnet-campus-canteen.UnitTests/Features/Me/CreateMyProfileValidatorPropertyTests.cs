using dotnet_campus_canteen.Features.Me.CreateMyProfile;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.Tests.Features.Me;

/// <summary>
/// Property checks for the phone-number FORMAT rule of <see cref="CreateMyProfileValidator"/>.
/// </summary>
public sealed class CreateMyProfileValidatorPropertyTests
{
  private static readonly CreateMyProfileValidator Validator = new();

  private static CreateMyProfileCommand WithPhone(string phone) =>
    new("u", "Ana", "Pop", phone, null);

  private static Gen<string> DigitStringOfLength(int min, int max) =>
    from len in Gen.Choose(min, max)
    from digits in Gen.ListOf(Gen.Choose(0, 9), len)
    select string.Concat(digits);

  // Generator: a string of 7..15 ASCII digits, optionally with a leading '+'.
  private static Arbitrary<string> ValidPhones() =>
    (from body in DigitStringOfLength(7, 15)
     from plus in Gen.Elements("", "+")
     select plus + body).ToArbitrary();

  // Generator: digit strings that are too short or too long (never valid length).
  private static Arbitrary<string> WrongLengthPhones() =>
    Gen.OneOf(DigitStringOfLength(1, 6), DigitStringOfLength(16, 25)).ToArbitrary();

  [Property]
  public Property Any_7_to_15_digit_phone_optionally_plus_is_accepted()
  {
    return Prop.ForAll(ValidPhones(), phone => Validator.Validate(WithPhone(phone)).IsValid);
  }

  [Property]
  public Property Any_wrong_length_digit_phone_is_rejected()
  {
    return Prop.ForAll(WrongLengthPhones(), phone => !Validator.Validate(WithPhone(phone)).IsValid);
  }

  [Property]
  public Property Any_phone_containing_a_letter_is_rejected()
  {
    // Insert a letter into an otherwise valid 10-digit number: must be rejected.
    return Prop.ForAll(Gen.Elements("abcXYZ".ToCharArray()).ToArbitrary(), letter =>
    {
      var phone = "07441" + letter + "3456";
      return !Validator.Validate(WithPhone(phone)).IsValid;
    });
  }
}
