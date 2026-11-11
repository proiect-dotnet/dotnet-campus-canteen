namespace dotnet_campus_canteen.Domain.MenuSuggestions;

// Overlap = the share of the day's real top-N sellers that a ranking also put in its top N, averaged over the held-out days.
public record DailyMenuSuggestionEvaluation(int HoldoutDays, int Size, double ModelOverlap, double SameWeekdayOverlap, double MostSoldOverlap)
{
  // A tie does not count as a win: the simpler rule would be enough.
  public bool BeatsBaselines => ModelOverlap > SameWeekdayOverlap && ModelOverlap > MostSoldOverlap;
}
