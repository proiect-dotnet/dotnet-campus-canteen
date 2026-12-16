using dotnet_campus_canteen.Features.Admin.Settings;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Admin.Settings;

/// <summary>
/// Unit tests for the centralized settings validation. In-range values are accepted and produce
/// the store string; each out-of-range field is rejected with the field-specific Error code.
/// The bounds come from <see cref="SettingsCatalog"/>, shared with the PUT handler and the
/// FsCheck property test, so validation can never drift from the test oracle.
/// </summary>
public sealed class SettingsValidatorTests
{
  // ---- In-range scalar int values are accepted and round-trip to a scalar string.

  [Theory]
  [InlineData(1)]
  [InlineData(20)]
  [InlineData(10_000)]
  public void Given_InRangeMaxOrdersPerWindow_When_Validated_Then_Accepted(int value)
  {
    var result = SettingsValidator.ValidateInt(SettingsCatalog.MaxOrdersPerWindow, value);

    result.IsSuccess.Should().BeTrue();
    result.Value.Should().Be(value.ToString());
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-5)]
  [InlineData(10_001)]
  public void Given_MaxOrdersPerWindowOutOfRange_When_Validated_Then_Rejected(int value)
  {
    var result = SettingsValidator.ValidateInt(SettingsCatalog.MaxOrdersPerWindow, value);

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidSetting:PickupWindow:MaxOrdersPerWindow");
  }

  [Theory]
  [InlineData(0)]
  [InlineData(10)]
  [InlineData(23)]
  public void Given_InRangeOrderCutoffHour_When_Validated_Then_Accepted(int value) =>
    SettingsValidator.ValidateInt(SettingsCatalog.OrderCutoffHour, value).IsSuccess.Should().BeTrue();

  [Theory]
  [InlineData(-1)]
  [InlineData(24)]
  public void Given_OutOfRangeOrderCutoffHour_When_Validated_Then_Rejected(int value)
  {
    var result = SettingsValidator.ValidateInt(SettingsCatalog.OrderCutoffHour, value);
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidSetting:Orders:OrderCutoffHour");
  }

  [Theory]
  [InlineData(-1)]
  [InlineData(60)]
  public void Given_OutOfRangeOrderCutoffMinute_When_Validated_Then_Rejected(int value) =>
    SettingsValidator.ValidateInt(SettingsCatalog.OrderCutoffMinute, value).IsFailure.Should().BeTrue();

  [Theory]
  [InlineData(-1)]
  [InlineData(101)]
  public void Given_OutOfRangeDiscountPercent_When_Validated_Then_Rejected(int value) =>
    SettingsValidator.ValidateInt(SettingsCatalog.DiscountPercent, value).IsFailure.Should().BeTrue();

  [Theory]
  [InlineData(0)]
  [InlineData(50)]
  [InlineData(100)]
  public void Given_InRangeDiscountPercent_When_Validated_Then_Accepted(int value) =>
    SettingsValidator.ValidateInt(SettingsCatalog.DiscountPercent, value).IsSuccess.Should().BeTrue();

  [Fact]
  public void Given_OfferDurationMinutesBelowOne_When_Validated_Then_Rejected() =>
    SettingsValidator.ValidateInt(SettingsCatalog.OfferDurationMinutes, 0).IsFailure.Should().BeTrue();

  [Fact]
  public void Given_NoShowThresholdBelowOne_When_Validated_Then_Rejected() =>
    SettingsValidator.ValidateInt(SettingsCatalog.NoShowThreshold, 0).IsFailure.Should().BeTrue();

  [Fact]
  public void Given_LookbackWindowDaysBelowOne_When_Validated_Then_Rejected() =>
    SettingsValidator.ValidateInt(SettingsCatalog.LookbackWindowDays, 0).IsFailure.Should().BeTrue();

  [Fact]
  public void Given_PenaltyDurationDaysZero_When_Validated_Then_Accepted() =>
    SettingsValidator.ValidateInt(SettingsCatalog.PenaltyDurationDays, 0).IsSuccess.Should().BeTrue();

  [Fact]
  public void Given_NegativePenaltyDurationDays_When_Validated_Then_Rejected() =>
    SettingsValidator.ValidateInt(SettingsCatalog.PenaltyDurationDays, -1).IsFailure.Should().BeTrue();

  [Fact]
  public void Given_AlmostReadyThresholdZero_When_Validated_Then_Accepted() =>
    SettingsValidator.ValidateInt(SettingsCatalog.AlmostReadyThresholdMinutes, 0).IsSuccess.Should().BeTrue();

  [Fact]
  public void Given_NegativeAlmostReadyThreshold_When_Validated_Then_Rejected() =>
    SettingsValidator.ValidateInt(SettingsCatalog.AlmostReadyThresholdMinutes, -1).IsFailure.Should().BeTrue();

  [Fact]
  public void Given_BackgroundCheckIntervalBelowOne_When_Validated_Then_Rejected() =>
    SettingsValidator.ValidateInt(SettingsCatalog.BackgroundCheckIntervalSeconds, 0).IsFailure.Should().BeTrue();

  // ---- bool: always accepted, serialized to lowercase json literal.

  [Theory]
  [InlineData(true, "true")]
  [InlineData(false, "false")]
  public void Given_BoolValue_When_Validated_Then_AcceptedAsLowercaseLiteral(bool value, string expected)
  {
    var result = SettingsValidator.ValidateBool(SettingsCatalog.BackgroundCheckEnabled, value);
    result.IsSuccess.Should().BeTrue();
    result.Value.Should().Be(expected);
  }

  // ---- int[] (DataSeeding): non-empty, every element within per-element bounds.

  [Fact]
  public void Given_InRangeLunchHours_When_Validated_Then_AcceptedAsJsonArray()
  {
    var result = SettingsValidator.ValidateIntArray(SettingsCatalog.LunchHours, new[] { 11, 12, 13 });
    result.IsSuccess.Should().BeTrue();
    result.Value.Should().Be("[11,12,13]");
  }

  [Fact]
  public void Given_EmptyHours_When_Validated_Then_Rejected()
  {
    var result = SettingsValidator.ValidateIntArray(SettingsCatalog.LunchHours, Array.Empty<int>());
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidSetting:DataSeeding:LunchHours");
  }

  [Theory]
  [InlineData(24)]
  [InlineData(-1)]
  public void Given_HourArrayWithOutOfRangeElement_When_Validated_Then_Rejected(int offending)
  {
    var result = SettingsValidator.ValidateIntArray(SettingsCatalog.DinnerHours, new[] { 17, offending });
    result.IsFailure.Should().BeTrue();
  }

  [Theory]
  [InlineData(60)]
  [InlineData(-1)]
  public void Given_SlotMinutesWithOutOfRangeElement_When_Validated_Then_Rejected(int offending)
  {
    var result = SettingsValidator.ValidateIntArray(SettingsCatalog.SlotMinutes, new[] { 0, offending });
    result.IsFailure.Should().BeTrue();
  }

  [Fact]
  public void Given_InRangeSlotMinutes_When_Validated_Then_Accepted() =>
    SettingsValidator.ValidateIntArray(SettingsCatalog.SlotMinutes, new[] { 0, 15, 30, 45 })
      .IsSuccess.Should().BeTrue();
}
