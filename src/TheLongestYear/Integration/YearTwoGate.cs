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
        internal static RunAction JudgeNight(RunState run, DifficultyStep level, IMonitor monitor)
        {
            if (!Calendar.IsMonthEnd(run.DayOfMonth)) return RunAction.Continue;
            SeasonStanding standing = Read(run, level);
            RunAction action = SeasonGate.Judge(standing, run.DayOfMonth);
            if (action != RunAction.FailReset) GrandpaShrineReadout.LightCandle();
            monitor.Log($"Year 2: {Describe(standing)} -> {action}, {Game1.getFarm().grandpaScore.Value} candle(s) burning.", LogLevel.Info);
            return action;
        }

        internal static string Describe(SeasonStanding s)
            => $"{s.Season} gate: friends {string.Join(", ", s.Core.Select(f => $"{f.Name} {f.Hearts}"))} of {s.HeartsDue}, "
               + $"others {s.OthersAtLevel} of {SeasonGate.OthersDue}; site {(s.SiteStopped ? "stopped" : "not stopped")}; "
               + $"Skull Cavern {s.Floor} of {s.FloorDue}; grandpa level {s.Grandpa.FarmerLevel} of {s.GrandpaDue.FarmerLevel}, "
               + $"hearts {s.Grandpa.Hearts} of {s.GrandpaDue.Hearts}; failed: {(s.Failed.Count == 0 ? "none" : string.Join(", ", s.Failed))}";
    }
}
