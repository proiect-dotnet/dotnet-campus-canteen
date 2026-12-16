using dotnet_campus_canteen.Features.Admin.Settings;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.Tests.Features.Admin.Settings;

/// <summary>
/// Property-based tests: for every scalar-int field, ANY value within its bounds is accepted and
/// round-trips, and ANY value outside is rejected. The bounds come from <see cref="SettingsCatalog"/>,
/// the very constants the handler validates against, so the generator and the production bounds can
/// never drift apart.
/// </summary>
public class SettingsValidatorPropertyTests
{
  private static readonly SettingsCatalog.FieldSpec[] IntFields =
  [
    SettingsCatalog.MaxOrdersPerWindow,
    SettingsCatalog.OrderCutoffHour,
    SettingsCatalog.OrderCutoffMinute,
    SettingsCatalog.AlmostReadyThresholdMinutes,
    SettingsCatalog.BackgroundCheckIntervalSeconds,
    SettingsCatalog.DiscountPercent,
    SettingsCatalog.OfferDurationMinutes,
    SettingsCatalog.NoShowThreshold,
    SettingsCatalog.LookbackWindowDays,
    SettingsCatalog.PenaltyDurationDays,
  ];

  [Property]
  public Property Given_InBoundsValue_When_Validated_Then_AcceptedAndRoundTrips()
  {
    var gen =
      from spec in Gen.Elements(IntFields)
      let bounds = spec.Bounds!
      from value in Gen.Choose(bounds.Min, bounds.Max == int.MaxValue ? int.MaxValue - 1 : bounds.Max)
      select (spec, value);

    return Prop.ForAll(Arb.From(gen), t =>
    {
      var result = SettingsValidator.ValidateInt(t.spec, t.value);
      return result.IsSuccess && result.Value == t.value.ToString();
    });
  }

  [Property]
  public Property Given_BelowMinimum_When_Validated_Then_Rejected()
  {
    // Only fields whose Min is above int.MinValue can have an "out of range below" case.
    var gen =
      from spec in Gen.Elements(IntFields.Where(f => f.Bounds!.Min > int.MinValue).ToArray())
      from delta in Gen.Choose(1, 1000)
      let value = spec.Bounds!.Min - delta
      select (spec, value);

    return Prop.ForAll(Arb.From(gen), t =>
      SettingsValidator.ValidateInt(t.spec, t.value).IsFailure);
  }

  [Property]
  public Property Given_AboveMaximum_When_Validated_Then_Rejected()
  {
    // Only fields with a finite max (< int.MaxValue) can have an "out of range above" case.
    var gen =
      from spec in Gen.Elements(IntFields.Where(f => f.Bounds!.Max < int.MaxValue).ToArray())
      from delta in Gen.Choose(1, 1000)
      let value = spec.Bounds!.Max + delta
      select (spec, value);

    return Prop.ForAll(Arb.From(gen), t =>
      SettingsValidator.ValidateInt(t.spec, t.value).IsFailure);
  }

  [Property]
  public Property Given_InBoundsIntArray_When_Validated_Then_Accepted()
  {
    SettingsCatalog.FieldSpec[] arrayFields =
    [
      SettingsCatalog.LunchHours,
      SettingsCatalog.DinnerHours,
      SettingsCatalog.SlotMinutes,
    ];

    var gen =
      from spec in Gen.Elements(arrayFields)
      let bounds = spec.Bounds!
      from values in Gen.Choose(bounds.Min, bounds.Max).NonEmptyListOf()
      select (spec, values: (IReadOnlyList<int>)values.ToArray());

    return Prop.ForAll(Arb.From(gen), t =>
      SettingsValidator.ValidateIntArray(t.spec, t.values).IsSuccess);
  }

  [Property]
  public Property Given_IntArrayWithOutOfRangeElement_When_Validated_Then_Rejected()
  {
    SettingsCatalog.FieldSpec[] arrayFields =
    [
      SettingsCatalog.LunchHours,
      SettingsCatalog.DinnerHours,
      SettingsCatalog.SlotMinutes,
    ];

    var gen =
      from spec in Gen.Elements(arrayFields)
      let bounds = spec.Bounds!
      from inRange in Gen.Choose(bounds.Min, bounds.Max).ListOf()
      from delta in Gen.Choose(1, 100)
      let values = (IReadOnlyList<int>)inRange.Append(bounds.Max + delta).ToArray()
      select (spec, values);

    return Prop.ForAll(Arb.From(gen), t =>
      SettingsValidator.ValidateIntArray(t.spec, t.values).IsFailure);
  }
}
