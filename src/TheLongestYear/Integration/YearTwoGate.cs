using System;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;

namespace TheLongestYear.Integration
{
    /// <summary>The Year 2 season gate read off the live game (rules in <see cref="SeasonGate"/>).</summary>
    internal static class YearTwoGate
    {
        internal static SeasonStanding Read(RunState run, DifficultyStep level)
        {
            Farmer who = Game1.player;
            return SeasonGate.Read(run, GrandpaShrineReadout.Town(), GrandpaShrineReadout.Points(who), who.Level, level);
        }

        /// <summary>Tonight's outcome. Grandpa's candle is lit only on a season that passes.</summary>
        internal static RunAction JudgeNight(MetaState meta, RunState run, DifficultyStep level, IMonitor monitor)
        {
            if (!Calendar.IsMonthEnd(run.DayOfMonth)) return RunAction.Continue;
            SeasonStanding standing = Read(run, level);
            RunAction action = SeasonGate.Judge(standing, run.DayOfMonth);
            if (action != RunAction.FailReset) GrandpaShrineReadout.LightCandle();
            else SeasonGate.Learn(meta, SeasonGate.ToldBy(standing.Failed, meta.KnownSeasonParts));
            monitor.Log($"Year 2: {Describe(standing)} -> {action}, {Game1.getFarm().grandpaScore.Value} candle(s) burning.", LogLevel.Info);
            return action;
        }

        internal static string Describe(SeasonStanding s)
            => $"{s.Season} gate: team [{string.Join(", ", s.Teammates.Select(t => $"{t.Name} {t.Hearts}"))}], {s.TeamReady} of {s.TeamDue} at {Team.HeartsDue} hearts; "
               + $"site {(s.SiteStopped ? "stopped" : "not stopped")}; "
               + $"Skull Cavern {s.Floor} of {s.FloorDue}; grandpa level {s.Grandpa.FarmerLevel} of {s.GrandpaDue.FarmerLevel}, "
               + $"hearts {s.Grandpa.Hearts} of {s.GrandpaDue.Hearts}; failed: {(s.Failed.Count == 0 ? "none" : string.Join(", ", s.Failed))}";
    }
}
