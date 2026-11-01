namespace dotnet_campus_canteen.Infrastructure.DataSeeding;

public record DataSeederOptions
{
    public int StudentCount { get; init; } = 25;
    public int MenuItemCount { get; init; } = 12;
    public int DailyMenuCount { get; init; } = 7;
    public int OrderCount { get; init; } = 30;
    public int? Seed { get; init; } = null;
}
