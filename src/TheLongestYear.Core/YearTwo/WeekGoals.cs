using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

public enum WeekGoalKind { Supply, Hearts, Walnuts }

/// <summary>A villager a goal can name: hearts now, and the most they can have.</summary>
public readonly record struct Townsperson(string Name, int Hearts, int MostHearts);

/// <summary>One goal on a Year 2 week's card.</summary>
public sealed class WeekGoal
{
    public WeekGoalKind Kind { get; set; }

    /// <summary>The villager (Hearts) or the parrot job (Supply).</summary>
    public string Subject { get; set; } = "";

    /// <summary>The supply wanted (Supply).</summary>
    public string ItemId { get; set; } = "";

    /// <summary>The heart level to reach, the walnuts to find, or the supplies wanted.</summary>
    public int Due { get; set; }

    /// <summary>Walnuts found on this farm when the goal was dealt.</summary>
    public int From { get; set; }

    /// <summary>Which of the week's cards it is on (1 is a double week's second card).</summary>
    public int List { get; set; }

    /// <summary>Reached. It stays reached if the hearts are lost again.</summary>
    public bool Done { get; set; }

    public bool Paid { get; set; }
}

/// <summary>
/// Year 2's weeks. The Community Center asks for nothing more, so a card's goals are supplies an open
/// parrot job lacks, a heart level with a named villager, or a number of walnuts (Jeff, 2026-12-21).
/// </summary>
public static class WeekGoals
{
    public const int PerCard = 3;
    public const int WalnutsDue = 10;
    private const int OfferSalt = 0x5E21, DealSalt = 0x5E22;

    private static readonly IReadOnlyDictionary<string, Theme> SupplyThemes = new Dictionary<string, Theme>(StringComparer.Ordinal)
    {
        ["(O)829"] = Theme.Foraging, ["(O)88"] = Theme.Foraging, ["(O)791"] = Theme.Foraging,
        ["(O)248"] = Theme.Farming, ["(O)250"] = Theme.Farming, ["(O)190"] = Theme.Farming, ["(O)252"] = Theme.Farming,
        ["(O)400"] = Theme.Farming, ["(O)260"] = Theme.Farming, ["(O)254"] = Theme.Farming, ["(O)270"] = Theme.Farming,
        ["(O)266"] = Theme.Farming, ["(O)421"] = Theme.Farming, ["(O)431"] = Theme.Farming, ["(O)274"] = Theme.Farming,
        ["(O)398"] = Theme.Farming, ["(O)268"] = Theme.Farming, ["(O)454"] = Theme.Farming, ["(O)830"] = Theme.Farming,
        ["(O)91"] = Theme.Farming, ["(O)834"] = Theme.Farming, ["(O)832"] = Theme.Farming, ["(O)613"] = Theme.Farming, ["(O)637"] = Theme.Farming,
        ["(O)838"] = Theme.Fishing, ["(O)701"] = Theme.Fishing, ["(O)162"] = Theme.Fishing, ["(O)837"] = Theme.Fishing,
        ["(O)128"] = Theme.Fishing, ["(O)130"] = Theme.Fishing, ["(O)155"] = Theme.Fishing, ["(O)267"] = Theme.Fishing,
        ["(O)82"] = Theme.Mining, ["(O)848"] = Theme.Mining,
        ["(O)424"] = Theme.Artisan, ["(O)226"] = Theme.Artisan,
        ["(O)851"] = Theme.Spelunking, ["(O)852"] = Theme.Spelunking,
    };

    /// <summary>The theme whose card asks for a parrot job's supply. Mixed asks for any of them.</summary>
    public static Theme? ThemeOf(string itemId) => SupplyThemes.TryGetValue(itemId, out Theme theme) ? theme : null;

    /// <summary>The week's two cards: themes not picked yet this season. The walnut card needs walnuts left to find.</summary>
    public static IReadOnlyList<Theme> Offer(int seed, int week, IReadOnlyCollection<Theme> picked, int walnutsLeft)
        => ThemeDomains.BoardThemes.Append(Theme.Friendship).Append(Theme.Walnuts)
            .Where(t => !picked.Contains(t) && (t != Theme.Walnuts || walnutsLeft >= WalnutsDue))
            .OrderBy(t => RollSeed.Mix(seed, week, OfferSalt, (int)t)).ThenBy(t => t)
            .Take(SelectionService.OfferSize).ToList();

    /// <summary>A card's goals. A gathering card asks for its open supplies first and fills up with people.</summary>
    /// <param name="taken">A double week's first card: nothing on it is asked for again.</param>
    public static List<WeekGoal> Deal(
        int seed, int week, Theme theme, RunState run, IEnumerable<Townsperson> town, int walnutsFound, int list = 0,
        IReadOnlyCollection<WeekGoal>? taken = null)
    {
        bool Taken(WeekGoalKind kind, string subject, string itemId = "")
            => taken?.Any(g => g.Kind == kind && g.Subject == subject && g.ItemId == itemId) == true;

        if (theme == Theme.Walnuts)
            return new List<WeekGoal> { new() { Kind = WeekGoalKind.Walnuts, Due = WalnutsDue, From = walnutsFound, List = list } };

        var goals = new List<WeekGoal>();
        if (theme != Theme.Friendship)
            goals.AddRange(run.ParrotSupplies.Keys.OrderBy(job => job, StringComparer.Ordinal)
                .SelectMany(job => ParrotJobs.Open(run, job)
                    .Where(s => (theme == Theme.Mixed || ThemeOf(s.ItemId) == theme) && !Taken(WeekGoalKind.Supply, job, s.ItemId))
                    // Never more of one job than it still takes.
                    .Take(ParrotJobs.Left(run, job) - (taken?.Count(g => g.Kind == WeekGoalKind.Supply && g.Subject == job) ?? 0))
                    .Select(s => (Job: job, Supply: s)))
                .Take(PerCard)
                .Select(s => new WeekGoal { Kind = WeekGoalKind.Supply, Subject = s.Job, ItemId = s.Supply.ItemId, Due = s.Supply.Count, List = list }));
        goals.AddRange(town.Where(p => p.Hearts < p.MostHearts && !Taken(WeekGoalKind.Hearts, p.Name))
            .OrderBy(p => p.Name, StringComparer.Ordinal).ToList()
            .Select((p, i) => (Person: p, Order: RollSeed.Mix(seed, week, DealSalt, (int)theme, i)))
            .OrderBy(p => p.Order).Take(PerCard - goals.Count)
            .Select(p => new WeekGoal { Kind = WeekGoalKind.Hearts, Subject = p.Person.Name, Due = p.Person.Hearts + 1, List = list }));
        return goals;
    }

    /// <summary>Mark every goal now reached. True when one was newly reached.</summary>
    public static bool Check(RunState run, Func<string, int> heartsWith, int walnutsFound)
    {
        bool any = false;
        foreach (WeekGoal goal in run.YearTwoGoals.Where(g => !g.Done))
        {
            goal.Done = goal.Kind switch
            {
                WeekGoalKind.Supply => ParrotJobs.IsHired(run, goal.Subject)
                    && ParrotJobs.Open(run, goal.Subject).All(s => s.ItemId != goal.ItemId),
                WeekGoalKind.Hearts => heartsWith(goal.Subject) >= goal.Due,
                _ => walnutsFound - goal.From >= goal.Due,
            };
            any |= goal.Done;
        }
        return any;
    }

    /// <summary>How many goals of a list were reached and not paid yet; they are marked paid.</summary>
    public static int MarkPaid(IEnumerable<WeekGoal> goals)
    {
        int paid = 0;
        foreach (WeekGoal goal in goals.Where(g => g.Done && !g.Paid))
        {
            goal.Paid = true;
            paid++;
        }
        return paid;
    }
}
