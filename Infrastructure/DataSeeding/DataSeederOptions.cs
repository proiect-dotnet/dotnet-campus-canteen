namespace dotnet_campus_canteen.Infrastructure.DataSeeding;

public record DataSeederOptions
{
    public int StudentCount { get; init; } = 25;
    public int MenuItemCount { get; init; } = 12;
    public int DailyMenuCount { get; init; } = 7;
    public int OrderCount { get; init; } = 30;
    public int? Seed { get; init; } = null;

    // Service hours used to build seed pickup slots. Null falls back to the seeder's
    // built-in defaults (lunch 11-13, dinner 17-18, quarter-hour slots).
    public int[]? LunchHours { get; init; } = null;
    public int[]? DinnerHours { get; init; } = null;
    public int[]? SlotMinutes { get; init; } = null;
}
