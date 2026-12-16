using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.MenuSuggestions;

// Simple rules on top of the demand scores. They reserve ingredients in a copy of the stock: the real stock is never changed.
public static class DailyMenuSelector
{
  // "Plenty" means the stock covers at least twice what the item's predicted portions need.
  public const int PlentyFactor = 2;

  public const string HighDemand = "high predicted demand";
  public const string ModerateDemand = "moderate predicted demand";
  public const string LowDemand = "low predicted demand";
  public const string PlentyOfIngredients = "uses ingredients we have plenty of";
  public const string NotOnYesterdaysMenu = "not on yesterday's menu";
  public const string RepeatedFromYesterday = "also on yesterday's menu (not enough other items)";
  public const string QuickToPrepare = "quick to prepare (balances the slower dishes)";

  public static IReadOnlyList<SuggestedMenuItem> Select(
    IReadOnlyCollection<MenuItemCandidate> candidates,
    IReadOnlyDictionary<Ingredient, int> stock,
    IReadOnlyCollection<Guid> previousDayMenuItemIds,
    int size,
    IReadOnlyDictionary<Guid, MenuItemRatingAdjustment>? ratings = null)
  {
    // Ties are broken by name and then by id, so the same input always gives the same menu.
    var byDemand = candidates
      .OrderByDescending(c => c.PredictedPortions)
      .ThenBy(c => c.MenuItem.Name, StringComparer.Ordinal)
      .ThenBy(c => c.MenuItem.Id)
      .ToList();

    // Student rating (optional): without ratings the ranking is exactly the demand ranking above.
    var ranked = ratings is null || ratings.Count == 0 ? byDemand : RankWithRatings(byDemand, ratings);

    // Variety: the items of yesterday's menu are used only when there are not enough other items.
    var previous = previousDayMenuItemIds.ToHashSet();
    var ordered = ranked
      .Where(c => !previous.Contains(c.MenuItem.Id))
      .Concat(ranked.Where(c => previous.Contains(c.MenuItem.Id)))
      .ToList();

    // Stock: an item is skipped when the ingredients left after the items already chosen do not cover its predicted portions.
    var remaining = new Dictionary<Ingredient, int>(stock);
    var selected = new List<MenuItemCandidate>();
    foreach (var candidate in ordered)
    {
      if (selected.Count >= size)
      {
        break;
      }

      if (TryReserve(candidate, remaining))
      {
        selected.Add(candidate);
      }
    }

    var quickLimit = Median(candidates.Select(c => c.PreparationMinutes).ToList());
    var balancedIn = BalanceQuickAndSlow(selected, ordered, remaining, quickLimit);

    return selected
      .Select(c => new SuggestedMenuItem(
        c.MenuItem.Id,
        c.MenuItem.Name,
        c.PredictedPortions,
        WithRatingNote(
          Reason(c, byDemand.IndexOf(c), byDemand.Count, stock, previous, ReferenceEquals(c, balancedIn)),
          c, byDemand, ranked, ratings)))
      .ToList();
  }

  // Demand weighted by the rating factor (1 for dishes without enough ratings). Same tie-breaks as the demand ranking.
  private static List<MenuItemCandidate> RankWithRatings(
    List<MenuItemCandidate> byDemand,
    IReadOnlyDictionary<Guid, MenuItemRatingAdjustment> ratings) =>
    byDemand
      .OrderByDescending(c => c.PredictedPortions * (ratings.TryGetValue(c.MenuItem.Id, out var r) ? r.Factor : 1.0))
      .ThenBy(c => c.MenuItem.Name, StringComparer.Ordinal)
      .ThenBy(c => c.MenuItem.Id)
      .ToList();

  // The rating is mentioned only when it changed the dish's place compared with the pure demand ranking.
  private static string WithRatingNote(
    string reason,
    MenuItemCandidate candidate,
    List<MenuItemCandidate> byDemand,
    List<MenuItemCandidate> ranked,
    IReadOnlyDictionary<Guid, MenuItemRatingAdjustment>? ratings)
  {
    if (ratings is null || !ratings.TryGetValue(candidate.MenuItem.Id, out var adjustment))
    {
      return reason;
    }

    var demandRank = byDemand.IndexOf(candidate);
    var ratedRank = ranked.IndexOf(candidate);
    return ratedRank == demandRank ? reason : $"{reason}, {adjustment.Describe(ratedRank < demandRank)}";
  }

  // Quick/slow balance: when every suggested item is slower than the median dish, the last (least wanted) one
  // is swapped for the best quick item that still fits in the stock. Returns the item swapped in, if any.
  private static MenuItemCandidate? BalanceQuickAndSlow(List<MenuItemCandidate> selected, IReadOnlyList<MenuItemCandidate> ordered, Dictionary<Ingredient, int> remaining, double quickLimit)
  {
    if (selected.Count < 2 || selected.Any(c => c.PreparationMinutes <= quickLimit))
    {
      return null;
    }

    var last = selected[^1];
    Release(last, remaining);
    foreach (var candidate in ordered)
    {
      if (candidate.PreparationMinutes <= quickLimit && !selected.Contains(candidate) && TryReserve(candidate, remaining))
      {
        selected[^1] = candidate;
        return candidate;
      }
    }

    TryReserve(last, remaining);
    return null;
  }

  private static Dictionary<Ingredient, int> Needs(MenuItemCandidate candidate) =>
    candidate.MenuItem.IngredientCounts.ToDictionary(pair => pair.Key, pair => pair.Value * candidate.PredictedPortions);

  private static bool TryReserve(MenuItemCandidate candidate, Dictionary<Ingredient, int> remaining)
  {
    var needs = Needs(candidate);
    if (needs.Any(need => remaining.GetValueOrDefault(need.Key) < need.Value))
    {
      return false;
    }

    foreach (var (ingredient, needed) in needs)
    {
      remaining[ingredient] = remaining.GetValueOrDefault(ingredient) - needed;
    }

    return true;
  }

  private static void Release(MenuItemCandidate candidate, Dictionary<Ingredient, int> remaining)
  {
    foreach (var (ingredient, needed) in Needs(candidate))
    {
      remaining[ingredient] = remaining.GetValueOrDefault(ingredient) + needed;
    }
  }

  private static double Median(IReadOnlyList<double> values)
  {
    if (values.Count == 0)
    {
      return 0;
    }

    var sorted = values.Order().ToList();
    var middle = sorted.Count / 2;
    return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
  }

  private static string Reason(MenuItemCandidate candidate, int demandRank, int candidateCount, IReadOnlyDictionary<Ingredient, int> stock, HashSet<Guid> previous, bool balancedIn)
  {
    var parts = new List<string> { DemandLevel(demandRank, candidateCount) };

    var needs = Needs(candidate);
    if (needs.Values.Any(needed => needed > 0) && needs.All(need => stock.GetValueOrDefault(need.Key) >= PlentyFactor * need.Value))
    {
      parts.Add(PlentyOfIngredients);
    }

    if (previous.Count > 0)
    {
      parts.Add(previous.Contains(candidate.MenuItem.Id) ? RepeatedFromYesterday : NotOnYesterdaysMenu);
    }

    if (balancedIn)
    {
      parts.Add(QuickToPrepare);
    }

    return string.Join(", ", parts);
  }

  // Thirds of the whole menu ranked by predicted portions: top third high, middle third moderate, the rest low.
  private static string DemandLevel(int rank, int count)
  {
    // (count + 2) / 3 is a ceiling division (ceil(count/3)); (2 * count + 2) / 3 is ceil(2*count/3),
    // so the boundaries split the ranked list into roughly equal thirds.
    if (rank < (count + 2) / 3)
    {
      return HighDemand;
    }

    return rank < (2 * count + 2) / 3 ? ModerateDemand : LowDemand;
  }
}
