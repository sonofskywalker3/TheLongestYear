using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.Availability;

/// <summary>Runs the Phase 2 effort rules in a fixed order for one id and takes the first that
/// claims it: mine nodes, geodes, monster drops, artifacts, animal products, artisan goods, fish
/// ponds, cooked dishes, crops, forage, saplings. Season-derived ids (fish, crab-pot, metals)
/// keep their Phase 1 effort and week. Results are memoised; an id being resolved reads as
/// unknown to itself, which breaks recipe cycles (a machine whose input is its own output).
/// Since the even-year spec (2026-08-28) every rule also places the id in time
/// (ItemEffort.EarliestWeek); <see cref="WeekOf"/> is the resolver the recursive rules use.</summary>
public sealed class EffortComposer
{
    private readonly EffortData _data;
    private readonly IReadOnlyDictionary<string, ItemAvailability> _seasonDerived;
    private readonly bool _hasKitchen;
    private readonly IReadOnlyList<PoolItem> _saplings;
    private readonly IReadOnlyList<PoolItem> _artifacts;
    private readonly IReadOnlyList<PoolItem> _books;
    private readonly DifficultyStep _step;
    private readonly WeekMode _mode;
    private readonly LocationWeeks? _locationWeeks;
    private readonly ShopWeeks? _shopWeeks;
    private readonly IReadOnlyDictionary<string, int> _weekRulings;
    private readonly IReadOnlyDictionary<string, Season> _seasonPins;
    private readonly Dictionary<string, ItemEffort?> _memo = new(StringComparer.Ordinal);
    private readonly HashSet<string> _visiting = new(StringComparer.Ordinal);

    public EffortComposer(EffortData data, IReadOnlyDictionary<string, ItemAvailability> seasonDerived, bool hasKitchen,
        IReadOnlyList<PoolItem>? saplings = null, IReadOnlyList<PoolItem>? artifacts = null,
        IReadOnlyList<PoolItem>? books = null, DifficultyStep step = DifficultyStep.Normal,
        WeekMode mode = WeekMode.Pacing, LocationWeeks? locationWeeks = null, ShopWeeks? shopWeeks = null,
        IReadOnlyDictionary<string, int>? weekRulings = null, IReadOnlyDictionary<string, Season>? seasonPins = null)
    {
        _weekRulings = weekRulings ?? new Dictionary<string, int>(StringComparer.Ordinal);
        _seasonPins = seasonPins ?? new Dictionary<string, Season>(StringComparer.Ordinal);
        _locationWeeks = locationWeeks;
        _shopWeeks = shopWeeks;
        _artifacts = artifacts ?? Array.Empty<PoolItem>();
        _books = books ?? Array.Empty<PoolItem>();
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _seasonDerived = seasonDerived ?? throw new ArgumentNullException(nameof(seasonDerived));
        _hasKitchen = hasKitchen;
        _saplings = saplings ?? Array.Empty<PoolItem>();
        _step = step;
        _mode = mode;
    }

    /// <summary>Effort for any id the model can place, or null. This is the resolver the
    /// recursive rules (artisan inputs, dish ingredients, pond fish) call.</summary>
    public int? EffortOf(string qualifiedId)
    {
        if (qualifiedId == null) return null;
        if (_seasonDerived.TryGetValue(qualifiedId, out ItemAvailability? season))
            return season.Effort;
        if (_visiting.Contains(qualifiedId)) return null;
        // An id only a week ruling places has the effort the model gives it, so a dish or a crafted
        // object made from it is placed too.
        return Resolve(qualifiedId)?.Effort
            ?? (_weekRulings.ContainsKey(qualifiedId) ? ItemAvailabilityModel.UnrecognisedEffort : null);
    }

    /// <summary>First week for any id the model has placed, or null. Season-derived ids answer
    /// from Phase 1; everything else runs the rules once and is memoised. A week ruling for the id
    /// (a supported mod's <c>WeekRulings</c>, the config's <c>AvailabilityWeekOverrides</c>) is
    /// applied here, so whatever is made from a ruled item is dated from the ruled week. The id's
    /// own stored answer stays the rules' (<see cref="Derive"/>); the model lays the ruling on it.</summary>
    public int? WeekOf(string qualifiedId)
    {
        if (qualifiedId == null) return null;
        if (_seasonDerived.TryGetValue(qualifiedId, out ItemAvailability? season))
            return Ruled(qualifiedId, season.PacingWeek, season.Week);
        // An id being resolved is unknown to itself, ruled or not: its own week is not settled yet,
        // so whether the model will accept its ruling is not either.
        if (_visiting.Contains(qualifiedId)) return null;
        int? week = Resolve(qualifiedId)?.EarliestWeek;
        return Ruled(qualifiedId, week, week);
    }

    /// <summary><paramref name="answer"/> with the id's week ruling laid on it, by the model's own test
    /// (<see cref="ItemAvailabilityModel"/>): a ruling earlier than the rules' pacing week is refused,
    /// any other moves the week later or places an id nothing placed.</summary>
    private int? Ruled(string qualifiedId, int? ruleWeek, int? answer)
    {
        if (!_weekRulings.TryGetValue(qualifiedId, out int ruled)) return answer;
        if (ruleWeek != null && ruled < ruleWeek.Value) return answer;
        // The model refuses both of an id's rulings when its season pin is earlier than the rules' week.
        if (ruleWeek != null && _seasonPins.TryGetValue(qualifiedId, out Season pin)
            && AvailabilityWeeks.FirstWeekOf(pin) < ruleWeek.Value) return answer;
        return answer == null ? ruled : Math.Max(answer.Value, ruled);
    }

    private EffortComposer? _tradeComposer;

    /// <summary>The week of an item a shop asks in trade for a seed (<see cref="ShopWeeks.BarterOnly"/>),
    /// from a second composer that reads no trades. Asked through <see cref="WeekOf"/>, the question
    /// could come back round to an item still being resolved, read it as unknown, and store that for
    /// good: Stardew Valley Expanded's Gold Carrot seed trade left vanilla's Spring Seeds unplaced
    /// because Wild Horseradish was mid-resolve when they were reached.</summary>
    private int? TradeWeekOf(string qualifiedId)
    {
        _tradeComposer ??= new EffortComposer(_data, _seasonDerived, _hasKitchen, _saplings, _artifacts, _books, _step, _mode,
            _locationWeeks, _shopWeeks?.WithoutTrades(), _weekRulings, _seasonPins);
        return _tradeComposer.WeekOf(qualifiedId);
    }

    private ItemEffort? Resolve(string qualifiedId)
    {
        if (_memo.TryGetValue(qualifiedId, out ItemEffort? memo))
            return memo;
        if (!_visiting.Add(qualifiedId))
            return null;
        try
        {
            ItemEffort? derived = Derive(qualifiedId);
            _memo[qualifiedId] = derived;
            return derived;
        }
        finally
        {
            _visiting.Remove(qualifiedId);
        }
    }

    /// <summary>Every rule that claims the id is asked, and the EARLIEST week wins (then the lower
    /// effort). First-claim-wins put Wood at week 5 (Recycling Machine) and Red Mushroom at week 9
    /// (Mushroom Box) because the machine rules ran before the natural ones (sim G, 2026-08-28).
    /// The rule order is kept only as the tiebreak.</summary>
    public ItemEffort? Derive(string qualifiedId)
    {
        ItemEffort? best = null;
        foreach (ItemEffort? raw in new[]
        {
            FishingTrashAvailability.Derive(qualifiedId),
            ShopAvailability.Derive(qualifiedId),
            MineralNodeAvailability.Derive(qualifiedId, _mode),
            GeodeAvailability.Derive(qualifiedId, _data.GeodeDrops, _mode),
            MonsterDropAvailability.Derive(qualifiedId, _data.MonsterDrops, _mode),
            ArtifactAvailability.Derive(qualifiedId, _data.ArtifactSpots, _mode, _locationWeeks?.OpenedEarly),
            AnimalProductAvailability.Derive(qualifiedId, _data.Animals, _data.Buildings),
            CropForageAvailability.DeriveCrop(qualifiedId, _data.Crops, _mode, _shopWeeks, TradeWeekOf),
            CropForageAvailability.DeriveForage(qualifiedId, _data.ForageSpawns, _mode, _locationWeeks),
            CropForageAvailability.DeriveSapling(qualifiedId, _saplings, _shopWeeks, _mode, TradeWeekOf),
            TapperAvailability.Derive(qualifiedId, _data, _locationWeeks, _mode),
            WildTreeAvailability.Derive(qualifiedId, _data, _locationWeeks, _mode),
            BeachTidePoolAvailability.Derive(qualifiedId, _locationWeeks, WeekOf, _mode),
            FruitTreeAvailability.Derive(qualifiedId, _data.FruitTrees, _shopWeeks, _mode),
            PoolArtifact(qualifiedId),
            PoolBook(qualifiedId),
            ArtisanAvailability.Derive(qualifiedId, _data, EffortOf, WeekOf, _shopWeeks),
            FishPondAvailability.Derive(qualifiedId, _data, EffortOf, WeekOf, _step),
            CookedDishAvailability.Derive(qualifiedId, _data, EffortOf, _hasKitchen, WeekOf, _step, _shopWeeks),
            CraftedItemAvailability.Derive(qualifiedId, _data, EffortOf, WeekOf, _step, _shopWeeks),
        })
        {
            ItemEffort? candidate = raw;
            if (candidate == null) continue;
            if (AvailabilityWeeks.LateFloors.TryGetValue(qualifiedId, out (int Week, string Note) late)
                && (candidate.EarliestWeek ?? 0) < late.Week)
                candidate = new ItemEffort(candidate.Effort, $"{candidate.Basis}; late floor: {late.Note}, week {late.Week} (for Jeff to confirm)",
                    late.Week, AvailabilityWeeks.SeasonOf(late.Week));
            if (IsArtifact(qualifiedId) && (candidate.EarliestWeek ?? AvailabilityWeeks.ArtifactWeek) < AvailabilityWeeks.ArtifactWeek)
                candidate = new ItemEffort(candidate.Effort, $"{candidate.Basis}; artifact floor, week {AvailabilityWeeks.ArtifactWeek}",
                    AvailabilityWeeks.ArtifactWeek, AvailabilityWeeks.SeasonOf(AvailabilityWeeks.ArtifactWeek));
            bool better = best == null
                || (candidate.EarliestWeek ?? int.MaxValue) < (best.EarliestWeek ?? int.MaxValue)
                || (candidate.EarliestWeek == best.EarliestWeek && candidate.Effort < best.Effort);
            if (better) best = candidate;
        }
        if (best?.EarliestWeek == null && OwnDigSpots(qualifiedId) is ItemEffort dug)
            best = dug;
        return best;
    }

    private const int PoolArtifactEffort = 4;
    private const string ObjectQualifier = "(O)";

    /// <summary>Data/Objects Type "Arch": geode drops, dig spots, monster drops and fishing chests
    /// all yield these, and every route waits for <see cref="AvailabilityWeeks.ArtifactWeek"/>.</summary>
    private bool IsArtifact(string qualifiedId)
    {
        string bare = qualifiedId.StartsWith(ObjectQualifier, StringComparison.Ordinal)
            ? qualifiedId.Substring(ObjectQualifier.Length) : qualifiedId;
        return _data.Objects.TryGetValue(bare, out RawObjectEntry? obj)
               && ItemKindClassifier.From(obj.Category, obj.Type) == ItemKind.Artifact;
    }

    /// <summary>An artifact the catalog's own pool lists but the spot data does not (five on the
    /// 2026-08-28 boards: Ancient Doll, Anchor, Bone Flute, Golden Relic, Prehistoric Handaxe):
    /// dig spots exist from day 1, so week 1 at a middling effort.</summary>
    private ItemEffort? PoolArtifact(string qualifiedId)
        => _artifacts.Any(a => a.ItemId == qualifiedId)
            ? new ItemEffort(PoolArtifactEffort, $"artifact (catalog pool, no spot row), week {AvailabilityWeeks.ArtifactWeek}, effort {PoolArtifactEffort}",
                AvailabilityWeeks.ArtifactWeek, Season.Spring)
            : null;

    private const string OwnDigSpotsNote = "own dig-spot chances (Data/Objects ArtifactSpotChances)";

    /// <summary>An artifact (Type "Arch") nothing else places, dug from the dig spots its own Data/Objects entry names
    /// (ArtifactSpotChances), on maps the walked weeks can date. Stardew Valley Expanded's
    /// Boomerang, Old Coin and Stone of Yoba carry ExcludeFromRandomSale, so the catalog pool that
    /// <see cref="PoolArtifact"/> reads skips them, and their spots are in that field, not in
    /// Data/Locations (mod-support work, 2026-10-08). Only a fallback: every placed item, vanilla's
    /// artifacts included, keeps the week and effort its own rules gave it, and a non-artifact with
    /// spot chances (vanilla's Lost Book, which the Town's dig spots hand out through a query) is
    /// left to its own rules.</summary>
    private ItemEffort? OwnDigSpots(string qualifiedId)
    {
        if (_locationWeeks == null || !IsArtifact(qualifiedId)) return null;
        var spots = new List<RawArtifactSpot>();
        foreach (RawArtifactSpot spot in _data.ObjectArtifactSpots)
            if (spot.ItemId == qualifiedId && _locationWeeks.TryGet(spot.Location ?? "", out _))
                spots.Add(spot);
        ItemEffort? dug = ArtifactAvailability.Derive(qualifiedId, spots, _mode, _locationWeeks.OpenedEarly);
        return dug == null ? null : dug with { Basis = $"{OwnDigSpotsNote}, {dug.Basis}" };
    }

    private const int PoolBookEffort = 5;

    private ItemEffort? PoolBook(string qualifiedId)
        => _books.Any(b => b.ItemId == qualifiedId) && AvailabilityWeeks.BookWeeks.TryGetValue(qualifiedId, out int week)
            ? new ItemEffort(PoolBookEffort, $"book (catalog pool), year-1 route, week {week}, effort {PoolBookEffort}",
                week, AvailabilityWeeks.SeasonOf(week))
            : null;

    /// <summary>Every Data/Objects id a rule claims and Phase 1 did not, plus the table ids that
    /// are not objects (hats, weapons: Adventurer's Guild rewards), in ordinal order.</summary>
    public IReadOnlyDictionary<string, ItemEffort> DeriveAll()
    {
        var result = new Dictionary<string, ItemEffort>(StringComparer.Ordinal);
        foreach (string bare in _data.Objects.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            string id = BundleParsing.NormalizeItemId(bare);
            if (_seasonDerived.ContainsKey(id)) continue;
            EffortOf(id);
            if (_memo.TryGetValue(id, out ItemEffort? effort) && effort != null)
                result[id] = effort;
        }
        foreach (string id in AvailabilityWeeks.GuildRewardWeeks.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (result.ContainsKey(id) || _seasonDerived.ContainsKey(id)) continue;
            ItemEffort? effort = ShopAvailability.Derive(id);
            if (effort != null) result[id] = effort;
        }
        return result;
    }
}
