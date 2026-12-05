using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.Availability;

/// <summary>Effort and first week for an artisan good (Data/Machines OutputRules + the machine's
/// own recipe in Data/CraftingRecipes): the cheapest qualifying input (recursively derived
/// through the composer's resolver), plus the machine's unlock effort, plus a step for how long
/// it runs. Minimum over every rule that outputs the item. The week is the later of the machine's
/// skill-level week (AvailabilityWeeks.MachineLevelWeek) and the input's own week, so Melon
/// Wine is not before Melon; an input nothing placed leaves the good unplaced.</summary>
public static class ArtisanAvailability
{
    private const int MinutesPerDay = 1440;
    /// <summary>A run of this many days or more is the long step (Wine's 6.9 days, Casks, Aged Roe).</summary>
    private const int LongDays = 4;
    private const int DefaultUnlockEffort = 1;
    private const int MidSkillLevel = 4;
    private const int HighSkillLevel = 8;
    private const int QuestUnlockEffort = 3;
    private const int NoInputEffort = 0;
    private const int UnresolvedInputEffort = ItemAvailabilityModel.UnrecognisedEffort;
    private const string SkillPrefix = "s";
    private const string FriendshipPrefix = "f";
    /// <summary>Skill level stood in for a quest, friendship or purchase unlock: the last thing a
    /// first-year player gets.</summary>
    public const int QuestUnlockLevel = 10;

    /// <param name="shopWeeks">The shops the walk placed, which date a machine recipe's shop rows.</param>
    public static ItemEffort? Derive(string qualifiedId, EffortData data, Func<string, int?> effortOf,
        Func<string, int?>? weekOf = null, ShopWeeks? shopWeeks = null)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (effortOf == null) throw new ArgumentNullException(nameof(effortOf));
        weekOf ??= _ => null;
        ItemEffort? best = null;
        foreach (RawMachineRule rule in data.MachineRules)
        {
            if (!rule.OutputItemIds.Contains(qualifiedId)) continue;
            if (!MachineObtainable(rule.MachineItemId, data, shopWeeks)) continue;
            (int inputEffort, string inputNote, int? inputWeek, bool hasInput) = InputEffort(rule, data, effortOf, weekOf);
            string? unlock = data.MachineUnlocks.TryGetValue(rule.MachineItemId, out string? u) ? u : null;
            int machine = MachineUnlockEffort(unlock);
            int time = TimeStep(rule.MinutesUntilReady, rule.DaysUntilReady);
            int effort = inputEffort + machine + time;
            int machineWeek = MachineWeek(rule.MachineItemId, unlock, data, shopWeeks);
            int runWeeks = RunDays(rule.MinutesUntilReady, rule.DaysUntilReady) / Calendar.DaysPerWeek;
            int? week = hasInput && inputWeek == null
                ? null
                : Math.Min(Calendar.WeeksPerYear, Math.Max(machineWeek, inputWeek ?? 1) + runWeeks);
            bool better = best == null
                || (week ?? int.MaxValue) < (best.EarliestWeek ?? int.MaxValue)
                || (week == best.EarliestWeek && effort < best.Effort);
            if (better)
                best = new ItemEffort(effort,
                    $"artisan, {rule.MachineItemId}: input {inputNote} ({inputEffort}) + machine {machine} + time {time}, "
                    + $"week {(week?.ToString() ?? "unknown")}, effort {effort}",
                    week, week == null ? null : AvailabilityWeeks.SeasonOf(week.Value), week);
        }
        return best;
    }

    private static (int Effort, string Note, int? Week, bool HasInput) InputEffort(
        RawMachineRule rule, EffortData data, Func<string, int?> effortOf, Func<string, int?> weekOf)
    {
        if (!string.IsNullOrEmpty(rule.RequiredItemId))
        {
            string id = BundleParsing.NormalizeItemId(rule.RequiredItemId);
            return (effortOf(id) ?? UnresolvedInputEffort, id, weekOf(id), true);
        }
        if (rule.RequiredTags.Count > 0)
        {
            int? cheapest = null;
            int? earliest = null;
            string cheapestId = "";
            foreach (string id in ContextTagMatcher.IdsMatchingAll(data.Objects, rule.RequiredTags))
            {
                int? e = effortOf(id);
                if (e != null && (cheapest == null || e < cheapest)) { cheapest = e; cheapestId = id; }
                int? w = weekOf(id);
                if (w != null && (earliest == null || w < earliest)) earliest = w;
            }
            string tags = string.Join("+", rule.RequiredTags);
            return cheapest == null
                ? (UnresolvedInputEffort, $"tags {tags} (no member derived)", earliest, true)
                : (cheapest.Value, $"cheapest {cheapestId} of {tags}", earliest, true);
        }
        return (NoInputEffort, "none", null, false);
    }

    /// <summary>A machine only makes a route when a first-year player can get the machine: a crafting
    /// recipe (Data/CraftingRecipes), a recipe shop row (Data/Shops) or a hand-ruled route
    /// (AvailabilityWeeks.MachineRouteWeeks). A machine with none of these is a reward or a
    /// placed object (the Statue Of True Perfection, (BC)280, makes Prismatic Shards with no input
    /// but needs 100% Perfection), so its outputs get no route from it. A recipe a shop sells counts
    /// only when a seller teaches it in year 1 (<see cref="CookedDishAvailability.RecipePriceWeek"/>),
    /// and a recipe with a "null" unlock that only an unplaced or flagged shop sells (the Flower
    /// Dance stall's) has no other route, so it is not one. A "null" recipe no shop sells at all
    /// keeps the special-order mail route (<see cref="MachineWeek"/>).</summary>
    public static bool MachineObtainable(string machineId, EffortData data, ShopWeeks? shopWeeks = null)
    {
        if (AvailabilityWeeks.MachineRouteWeeks.ContainsKey(machineId)) return true;
        bool soldByShop = data.RecipePrices.ContainsKey(machineId)
            || data.RecipeShopRows.Any(row => row != null && BundleParsing.NormalizeItemId(row.ItemId) == machineId);
        bool sellerTeaches = soldByShop && CookedDishAvailability.RecipePriceWeek(machineId, data, shopWeeks) != null;
        if (sellerTeaches) return true;
        if (!data.MachineUnlocks.TryGetValue(machineId, out string? unlock)) return false;
        return !(soldByShop && IsNullUnlock(unlock));
    }

    /// <summary>An unlock that names no skill, friendship or default: the recipe comes from a shop,
    /// letter or event.</summary>
    private static bool IsNullUnlock(string? unlock)
    {
        string text = (unlock ?? "").Trim();
        return text.Length == 0 || text.Equals("null", StringComparison.OrdinalIgnoreCase)
            || text.Equals("none", StringComparison.OrdinalIgnoreCase);
    }

    private static readonly string[] ChanceQueries =
        { "RANDOM", "SYNCED_RANDOM", "SYNCED_CHOICE", "SYNCED_SUMMER_RAIN_RANDOM", "SYNCED_DAY_RANDOM" };

    /// <summary>True when a machine output's condition holds a random roll (the Recycling Machine's
    /// "RANDOM 0.1" Cloth from a Soggy Newspaper). Such an output is luck, so it dates nothing: the
    /// readers leave it out of the rule's outputs and the item keeps its dependable routes.</summary>
    public static bool IsChanceOutput(string? condition)
    {
        // Commas inside a quoted ANY argument are not clause breaks; an ANY is read as no roll, the
        // way ConditionSeasons reads it.
        foreach (string clause in SeasonClauses.Split(condition ?? ""))
        {
            string key = clause.Trim().TrimStart('!').Split(' ')[0];
            if (ChanceQueries.Contains(key, StringComparer.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>1 for a machine unlocked by default or a skill level under 4, 2 for levels 4 to 7,
    /// 3 for level 8 and up or a friendship, quest or purchase unlock ("null" in the recipe data).</summary>
    public static int MachineUnlockEffort(string? unlockCondition)
    {
        int level = MachineUnlockLevel(unlockCondition);
        if (level == QuestUnlockLevel) return QuestUnlockEffort;
        if (level == 0) return DefaultUnlockEffort;
        return level < MidSkillLevel ? DefaultUnlockEffort : level < HighSkillLevel ? 2 : QuestUnlockEffort;
    }

    /// <summary>Skill level a machine recipe needs; 0 for a default recipe, 10 for anything a
    /// quest, friendship or purchase gates.</summary>
    public static int MachineUnlockLevel(string? unlockCondition)
    {
        string text = (unlockCondition ?? "").Trim();
        if (text.Equals("default", StringComparison.OrdinalIgnoreCase)) return 0;
        if (IsNullUnlock(text)) return QuestUnlockLevel;
        string[] tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens[0].Equals(FriendshipPrefix, StringComparison.OrdinalIgnoreCase)) return QuestUnlockLevel;
        if (tokens[0].Equals(SkillPrefix, StringComparison.OrdinalIgnoreCase)) tokens = tokens.Skip(1).ToArray();
        return tokens.Length >= 2 && int.TryParse(tokens[^1], out int level) ? level : QuestUnlockLevel;
    }

    public static int TimeStep(int minutesUntilReady, int daysUntilReady)
    {
        int minutes = daysUntilReady >= 0 ? daysUntilReady * MinutesPerDay : minutesUntilReady;
        if (minutes < MinutesPerDay) return 0;
        return minutes < LongDays * MinutesPerDay ? 1 : 2;
    }

    /// <summary>Days a machine run takes, from whichever field the rule set.</summary>
    private static int RunDays(int minutesUntilReady, int daysUntilReady)
        => daysUntilReady >= 0 ? daysUntilReady : minutesUntilReady / MinutesPerDay;

    /// <summary>Week a machine's recipe is realistically in hand: the later of a skill/friendship
    /// unlock and the week a shop teaches the recipe (<see cref="CookedDishAvailability.RecipePriceWeek"/>:
    /// a row at an unplaced or flagged shop teaches nothing, a placed one waits for the later of its
    /// price and its shop), then the earlier of that and any route with no recipe field
    /// (AvailabilityWeeks.MachineRouteWeeks). A machine with none of these placed lands at the
    /// special-order mail week.</summary>
    public static int MachineWeek(string machineId, string? unlock, EffortData data, ShopWeeks? shopWeeks = null)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        string text = (unlock ?? "").Trim();
        string[] tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int? week = null;
        if (tokens.Length >= 3 && tokens[0].Equals(FriendshipPrefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(tokens[^1], out int hearts))
            week = UnlockWeeks.ForFriendship(tokens[1], hearts) ?? AvailabilityWeeks.UnknownWeek;
        else if (MachineUnlockLevel(unlock) != QuestUnlockLevel)
            week = AvailabilityWeeks.MachineLevelWeek(MachineUnlockLevel(unlock));
        if (CookedDishAvailability.RecipePriceWeek(machineId, data, shopWeeks) is int shopWeek)
            week = Math.Min(week ?? int.MaxValue, shopWeek);
        if (AvailabilityWeeks.MachineRouteWeeks.TryGetValue(machineId, out (int Week, string Note) route))
            week = Math.Min(week ?? int.MaxValue, route.Week);
        return week ?? AvailabilityWeeks.SpecialOrderMachineWeek;
    }
}
