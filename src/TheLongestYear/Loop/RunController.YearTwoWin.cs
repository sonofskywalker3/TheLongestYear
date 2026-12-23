using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>What a won Year 2 leads to until there is a Year 3: a copy of the farm, a notice, and another loop.</summary>
    internal sealed partial class RunController
    {
        /// <summary>The game's own two visits from grandpa. The candles are ours in Year 2, so he never judges them.</summary>
        private static readonly string[] GrandpaVisits = { "558291", "558292" };

        private bool _yearThreeNoticePending;

        /// <summary>The night Winter's gate passes. Remembered in that night's save, so quitting on the
        /// morning after comes back to it.</summary>
        private void WinYearTwo()
        {
            _store.State.Year2Won = true;
            foreach (string visit in GrandpaVisits) Game1.player.eventsSeen.Add(visit);
            _monitor.Log("Year 2 is won.", LogLevel.Info);
            Earn(JpSource.Checkpoints, Jp.CheckpointBonus(Run.WeekOfYear));
        }

        /// <summary>Polled every tick, for a clear screen: under another mod's scene the JP shop could not
        /// open after the answer, and the win's points would go unspent.</summary>
        private void TickYearThreeNotice()
        {
            if (!_yearThreeNoticePending || !ScreenIsClear) return;
            _yearThreeNoticePending = false;
            ShowYearThreeNotice();
        }

        /// <summary>Spring 1 of year 3. One answer, as at the Year 2 notice: loop again.</summary>
        private void ShowYearThreeNotice()
        {
            ClearSave.EnsureYearTwo(_store.State, _monitor);
            bool kept = !string.IsNullOrEmpty(_store.State.YearTwoClearSaveName);
            var responses = new[] { new Response("loop", Strings.Get("dialog.year2wall.loop")) };
            Game1.currentLocation.createQuestionDialogue(Strings.Get(kept ? "dialog.year3wall.prompt" : "dialog.year3wall.prompt-not-kept"), responses, (Farmer _, string _) =>
            {
                _monitor.Log("Year 3 notice: loop Year 2 again.", LogLevel.Info);
                _store.State.Year2Won = false;
                _store.Save();
                DeferContinue(StartRewindChain);
            });
        }
    }
}
