using dotnet_campus_canteen.Domain.Offers;

namespace dotnet_campus_canteen.Features.Offers;

public class LastMinuteOfferOptions
{
  public const string SectionName = "LastMinuteOffers";

  /// <summary>Discount applied to the real price of the uncollected portion, in percent (1-90).</summary>
  public int DiscountPercent { get; set; } = LastMinuteOfferPolicy.DefaultDiscountPercent;

  /// <summary>How long an offer stays open after the order was marked NoShow, in minutes (5-240).</summary>
  public int OfferDurationMinutes { get; set; } = LastMinuteOfferPolicy.DefaultOfferDurationMinutes;

  /// <summary>Returns the configured discount when within [1, 90], or the default (50) otherwise.</summary>
  public int GetEffectiveDiscountPercent() =>
    DiscountPercent is >= LastMinuteOfferPolicy.MinDiscountPercent and <= LastMinuteOfferPolicy.MaxDiscountPercent
      ? DiscountPercent
      : LastMinuteOfferPolicy.DefaultDiscountPercent;

  /// <summary>Returns the configured duration when within [5, 240] minutes, or the default (60) otherwise.</summary>
  public TimeSpan GetEffectiveDuration() =>
    TimeSpan.FromMinutes(
      OfferDurationMinutes is >= LastMinuteOfferPolicy.MinOfferDurationMinutes and <= LastMinuteOfferPolicy.MaxOfferDurationMinutes
        ? OfferDurationMinutes
        : LastMinuteOfferPolicy.DefaultOfferDurationMinutes);
}
