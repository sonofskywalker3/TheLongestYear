using System;
using System.Collections.Generic;

namespace TheLongestYear.Core.YearTwo;

/// <summary>What Year 2 pays JP for besides the week's goals: walnuts found, hearts gained, parrot jobs
/// finished and sites stopped. Each pays once a loop, and nothing the loop began with pays.</summary>
public static class YearTwoPay
{
    // Stand-in numbers until the economy is tuned.
    public const int Walnut = 2, Heart = 10, ParrotJob = 60, Site = 300;

    public const string WalnutsDouble = "walnut_jp_up", WalnutsUnpaid = "walnut_jp_off",
        GiftsUp = "gifts_up", GiftsDown = "gifts_down";
    private const double GiftStep = 0.25;

    public static bool HasStarted(RunState run) => run.WalnutsPaid >= 0;

    /// <summary>The loop's starting point: what is here already earns nothing.</summary>
    public static void Start(RunState run, int walnutsFound, IEnumerable<KeyValuePair<string, int>> hearts)
    {
        run.WalnutsPaid = walnutsFound;
        run.HeartsPaid.Clear();
        foreach ((string name, int count) in hearts) run.HeartsPaid[name] = count;
    }

    /// <summary>JP for walnuts found since the last call. Unpaid ones are not owed later.</summary>
    public static long ForWalnuts(RunState run, int walnutsFound, bool doubled, bool unpaid)
    {
        int found = walnutsFound - run.WalnutsPaid;
        if (!HasStarted(run) || found <= 0) return 0;
        run.WalnutsPaid = walnutsFound;
        return unpaid ? 0 : (long)found * Walnut * (doubled ? 2 : 1);
    }

    /// <summary>JP for hearts above the most each villager has had this loop.</summary>
    public static long ForHearts(RunState run, IEnumerable<KeyValuePair<string, int>> hearts)
    {
        if (!HasStarted(run)) return 0;
        long jp = 0;
        foreach ((string name, int count) in hearts)
        {
            int before = run.HeartsPaid.GetValueOrDefault(name);
            if (count <= before) continue;
            jp += (count - before) * Heart;
            run.HeartsPaid[name] = count;
        }
        return jp;
    }

    /// <summary>Friendship a gift gives under the week's effects. A disliked gift is left alone.</summary>
    public static int Gift(int amount, bool namedThisWeek, bool giftsUp, bool giftsDown)
        => amount <= 0 ? amount
            : (int)Math.Round(amount * (1 + (giftsUp && namedThisWeek ? GiftStep : 0) - (giftsDown ? GiftStep : 0)));
}
