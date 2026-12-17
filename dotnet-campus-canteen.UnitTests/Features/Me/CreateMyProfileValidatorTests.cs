using dotnet_campus_canteen.Features.Me.CreateMyProfile;
using FluentValidation.TestHelper;

namespace dotnet_campus_canteen.Tests.Features.Me;

public class CreateMyProfileValidatorTests
{
  private readonly CreateMyProfileValidator _validator = new();

  private static CreateMyProfileCommand Valid() => new(
    UserId: "user-1",
    FirstName: "Ana",
    LastName: "Pop",
    PhoneNumber: "0744123456",
    Allergies: null);

  [Fact]
  public void Given_ValidProfile_When_Validating_Then_Passes()
  {
    _validator.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Given_BlankPhone_When_Validating_Then_Fails(string phone)
  {
    _validator.TestValidate(Valid() with { PhoneNumber = phone })
      .ShouldHaveValidationErrorFor(c => c.PhoneNumber);
  }

  [Theory]
  [InlineData("abc")]
  [InlineData("123")]            // too short (<7)
  [InlineData("12345678901234567")] // too long (>15)
  [InlineData("+40 744 no")]     // letters
  public void Given_MalformedPhone_When_Validating_Then_Fails(string phone)
  {
    _validator.TestValidate(Valid() with { PhoneNumber = phone })
      .ShouldHaveValidationErrorFor(c => c.PhoneNumber);
  }

  [Theory]
  [InlineData("0744123456")]
  [InlineData("+40744123456")]
  [InlineData("1234567")]        // exactly 7 digits
  public void Given_PlausiblePhone_When_Validating_Then_Passes(string phone)
  {
    _validator.TestValidate(Valid() with { PhoneNumber = phone })
      .ShouldNotHaveAnyValidationErrors();
  }

  [Fact]
  public void Given_OverlongFirstName_When_Validating_Then_Fails()
  {
    var longName = new string('x', CreateMyProfileValidator.MaxNameLength + 1);
    _validator.TestValidate(Valid() with { FirstName = longName })
      .ShouldHaveValidationErrorFor(c => c.FirstName);
  }

  [Fact]
  public void Given_NullNames_When_Validating_Then_Passes()
  {
    // Names are optional on the wire (they can come from the token); null must be allowed.
    _validator.TestValidate(Valid() with { FirstName = null!, LastName = null! })
      .ShouldNotHaveAnyValidationErrors();
  }
}
