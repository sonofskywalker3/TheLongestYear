using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using CoreSeason = TheLongestYear.Core.Season;

namespace TheLongestYear.Loop
{
    /// <summary>Year 2's weeks (<see cref="WeekGoals"/>) and what else it pays JP for (<see cref="YearTwoPay"/>).</summary>
    internal sealed partial class RunController
    {
        private const int AllWalnuts = 130;
        private const uint WeekCheckTicks = 60;

        public bool IsYearTwo => _store.State.Year2Started;

        private static int WalnutsFound => Game1.netWorldState.Value.GoldenWalnutsFound;

        private static int HeartsWith(string name) => Game1.player.getFriendshipHeartLevelForNPC(name);

        /// <summary>Everyone the farmer has met who counts hearts.</summary>
        private static List<Townsperson> Town()
            => Game1.player.friendshipData.Keys
                .Select(name => Game1.getCharacterFromName(name))
                .Where(npc => npc != null && npc.CanSocialize)
                .Select(npc => new Townsperson(npc.Name, HeartsWith(npc.Name), MostHearts(npc)))
                .ToList();

        /// <summary>Someone who can be courted stops at 8 hearts until given a bouquet.</summary>
        private static int MostHearts(NPC npc)
        {
            const int HeartsBeforeBouquet = 8;
            int most = Utility.GetMaximumHeartsForCharacter(npc);
            bool courted = Game1.player.friendshipData.TryGetValue(npc.Name, out Friendship f) && (f.IsDating() || f.IsMarried() || f.IsRoommate());
            return npc.datable.Value && !courted ? Math.Min(most, HeartsBeforeBouquet) : most;
        }

        private static Dictionary<string, int> AllHearts() => Town().ToDictionary(p => p.Name, p => p.Hearts);

        private WeekOffer YearTwoOffer(int week, IReadOnlyCollection<Theme> picked)
            => new(WeekGoals.Offer(Run.Seed, week, picked, AllWalnuts - WalnutsFound));

        private int YearTwoAskable(Theme theme)
            => theme == Theme.Walnuts && AllWalnuts - WalnutsFound < WeekGoals.WalnutsDue ? 0 : WeekGoals.PerCard;

        private IReadOnlyList<Theme> YearTwoCandidates(IReadOnlyCollection<Theme> picked)
            => Enum.GetValues<Theme>().Where(t => !picked.Contains(t) && YearTwoAskable(t) > 0).ToList();

        /// <summary>The goals a Year 2 card shows: the week's own once its theme is picked, otherwise what the pick would deal.</summary>
        public IReadOnlyList<WeekGoal> YearTwoGoalsFor(Theme theme, int week)
        {
            if (week == Run.WeekOfYear && Run.OfferPresentedWeek == week)
            {
                if (Run.CurrentSelection == theme) return YearTwoGoalsOf(FirstCardSlot).ToList();
                if (Run.SecondSelection == theme) return YearTwoGoalsOf(SecondCardSlot).ToList();
            }
            return WeekGoals.Deal(Run.Seed, week, theme, Run, Town(), WalnutsFound);
        }

        private IEnumerable<WeekGoal> YearTwoGoalsOf(int list) => Run.YearTwoGoals.Where(g => g.List == list);

        private void DealYearTwoGoals()
        {
            Run.YearTwoGoals.Clear();
            if (Run.CurrentSelection is Theme first)
                Run.YearTwoGoals.AddRange(WeekGoals.Deal(Run.Seed, Run.WeekOfYear, first, Run, Town(), WalnutsFound, FirstCardSlot));
            if (Run.SecondSelection is Theme second)
                Run.YearTwoGoals.AddRange(WeekGoals.Deal(Run.Seed, Run.WeekOfYear, second, Run, Town(), WalnutsFound, SecondCardSlot));
            _monitor.Log("Year 2: this week's goals: " + string.Join(", ",
                Run.YearTwoGoals.Select(g => $"{g.Kind} {g.Subject} {g.ItemId} {g.Due}".Replace("  ", " "))) + ".", LogLevel.Info);
        }

        /// <summary>The first morning of a Year 2 loop: nothing already here earns JP.</summary>
        private void StartYearTwoPay() => YearTwoPay.Start(Run, WalnutsFound, AllHearts());

        /// <summary>Once a second: walnuts found pay at once, and goals reached tick on the quest.</summary>
        public void TickYearTwoWeek(uint ticks)
        {
            if (ticks % WeekCheckTicks != 0 || !Context.IsWorldReady || !Context.IsMainPlayer || !RunActivation.IsActive || !IsYearTwo
                || YearTwoRewind.Arriving || Game1.newDay) return;
            if (!YearTwoPay.HasStarted(Run)) StartYearTwoPay();
            Earn(JpSource.Walnuts, YearTwoPay.ForWalnuts(Run, WalnutsFound,
                ActiveEffectsProvider.ActiveBonus(YearTwoPay.WalnutsDouble), ActiveEffectsProvider.ActiveLiability(YearTwoPay.WalnutsUnpaid)));
            if (WeekGoals.Check(Run, HeartsWith, WalnutsFound)) _questService?.OnItemDonated();
        }

        /// <summary>The night's pay for hearts gained, before the save.</summary>
        private void PayYearTwoHearts()
        {
            if (!IsYearTwo) return;
            if (WeekGoals.Check(Run, HeartsWith, WalnutsFound)) _questService?.OnItemDonated();
            Earn(JpSource.Hearts, YearTwoPay.ForHearts(Run, AllHearts()));
        }

        public void PayParrotJob() => Earn(JpSource.ParrotJobs, YearTwoPay.ParrotJob);

        private void Earn(JpSource source, long jp)
        {
            if (jp <= 0) return;
            jp = JpBoostHelper.Apply(_store.State, jp);
            _store.State.JunimoPoints += jp;
            Run.RecordJpEarned(source, jp);
            _monitor.Log($"Year 2: {source} +{jp} JP (now {_store.State.JunimoPoints}).", LogLevel.Info);
        }
    }
}
