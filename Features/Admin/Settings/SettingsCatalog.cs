using dotnet_campus_canteen.Features.Offers;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Students;
using dotnet_campus_canteen.Infrastructure.DataSeeding;

namespace dotnet_campus_canteen.Features.Admin.Settings;

/// <summary>
/// The single source of truth for which operational settings are runtime-editable, their
/// namespaced config keys, their validation bounds, and their value kinds. The GET/PUT
/// handlers and the FsCheck property tests both read these constants, so bounds can never
/// drift between validation and the test oracle.
///
/// EXCLUDED on purpose (secrets / infrastructure, never exposed here): ConnectionStrings,
/// RabbitMq, Keycloak, Outbox, Encryption, Payments, ExchangeRate, Logging.
/// </summary>
public static class SettingsCatalog
{
  public enum FieldKind
  {
    Int,
    Bool,
    IntArray,
  }

  /// <summary>Inclusive integer bounds for a scalar int field, or per-element bounds for an int[] field.</summary>
  public sealed record IntBounds(int Min, int Max)
  {
    public bool Contains(int value) => value >= Min && value <= Max;
  }

  public sealed record FieldSpec(
    string Section,
    string Field,
    FieldKind Kind,
    IntBounds? Bounds)
  {
    /// <summary>Namespaced config key, e.g. "Orders:OrderCutoffHour". Maps 1:1 to a config key.</summary>
    public string Key => $"{Section}:{Field}";
  }

  // --- Section + field name constants (mirror the Options classes) ---
  public static class Sections
  {
    public const string PickupWindow = PickupWindowOptions.SectionName;
    public const string Orders = OrdersOptions.SectionName;
    public const string ReadyTime = ReadyTimeOptions.SectionName;
    public const string LastMinuteOffers = LastMinuteOfferOptions.SectionName;
    public const string NoShowPenalty = NoShowPenaltyOptions.SectionName;
    public const string DataSeeding = DataSeedingOptions.SectionName;
  }

  // Bounds (centralized). Rationale per field documented inline.
  // Lower bound 1 per the task spec; an explicit upper ceiling prevents a value so large it
  // effectively disables the pickup-window capacity cap.
  public static readonly FieldSpec MaxOrdersPerWindow =
    new(Sections.PickupWindow, "MaxOrdersPerWindow", FieldKind.Int, new IntBounds(1, 10_000));

  public static readonly FieldSpec OrderCutoffHour =
    new(Sections.Orders, "OrderCutoffHour", FieldKind.Int, new IntBounds(0, 23));

  public static readonly FieldSpec OrderCutoffMinute =
    new(Sections.Orders, "OrderCutoffMinute", FieldKind.Int, new IntBounds(0, 59));

  public static readonly FieldSpec AlmostReadyThresholdMinutes =
    new(Sections.ReadyTime, "AlmostReadyThresholdMinutes", FieldKind.Int, new IntBounds(0, int.MaxValue));

  public static readonly FieldSpec BackgroundCheckEnabled =
    new(Sections.ReadyTime, "BackgroundCheckEnabled", FieldKind.Bool, null);

  public static readonly FieldSpec BackgroundCheckIntervalSeconds =
    new(Sections.ReadyTime, "BackgroundCheckIntervalSeconds", FieldKind.Int, new IntBounds(1, int.MaxValue));

  public static readonly FieldSpec DiscountPercent =
    new(Sections.LastMinuteOffers, "DiscountPercent", FieldKind.Int, new IntBounds(0, 100));

  public static readonly FieldSpec OfferDurationMinutes =
    new(Sections.LastMinuteOffers, "OfferDurationMinutes", FieldKind.Int, new IntBounds(1, int.MaxValue));

  public static readonly FieldSpec NoShowThreshold =
    new(Sections.NoShowPenalty, "NoShowThreshold", FieldKind.Int, new IntBounds(1, int.MaxValue));

  public static readonly FieldSpec LookbackWindowDays =
    new(Sections.NoShowPenalty, "LookbackWindowDays", FieldKind.Int, new IntBounds(1, int.MaxValue));

  public static readonly FieldSpec PenaltyDurationDays =
    new(Sections.NoShowPenalty, "PenaltyDurationDays", FieldKind.Int, new IntBounds(0, int.MaxValue));

  public static readonly FieldSpec LunchHours =
    new(Sections.DataSeeding, "LunchHours", FieldKind.IntArray, new IntBounds(0, 23));

  public static readonly FieldSpec DinnerHours =
    new(Sections.DataSeeding, "DinnerHours", FieldKind.IntArray, new IntBounds(0, 23));

  public static readonly FieldSpec SlotMinutes =
    new(Sections.DataSeeding, "SlotMinutes", FieldKind.IntArray, new IntBounds(0, 59));

  /// <summary>Every editable field, in a stable order (grouped by section).</summary>
  public static readonly IReadOnlyList<FieldSpec> AllFields =
  [
    MaxOrdersPerWindow,
    OrderCutoffHour,
    OrderCutoffMinute,
    AlmostReadyThresholdMinutes,
    BackgroundCheckEnabled,
    BackgroundCheckIntervalSeconds,
    DiscountPercent,
    OfferDurationMinutes,
    NoShowThreshold,
    LookbackWindowDays,
    PenaltyDurationDays,
    LunchHours,
    DinnerHours,
    SlotMinutes,
  ];

  /// <summary>The six editable section names, in display order.</summary>
  public static readonly IReadOnlyList<string> AllSections =
  [
    Sections.PickupWindow,
    Sections.Orders,
    Sections.ReadyTime,
    Sections.LastMinuteOffers,
    Sections.NoShowPenalty,
    Sections.DataSeeding,
  ];
}
