using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Integration;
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
        /// <param name="firstCard">On a double week's second card, the first card's theme.</param>
        public IReadOnlyList<WeekGoal> YearTwoGoalsFor(Theme theme, int week, Theme? firstCard = null)
        {
            if (week == Run.WeekOfYear && Run.OfferPresentedWeek == week)
            {
                if (Run.CurrentSelection == theme) return YearTwoGoalsOf(FirstCardSlot).ToList();
                if (Run.SecondSelection == theme) return YearTwoGoalsOf(SecondCardSlot).ToList();
            }
            return WeekGoals.Deal(Run.Seed, week, theme, Run, Town().Where(p => !FallingOut.IsApart(Run, p.Name)), WalnutsFound,
                taken: firstCard is Theme first ? YearTwoGoalsFor(first, week) : null);
        }

        private IEnumerable<WeekGoal> YearTwoGoalsOf(int list) => Run.YearTwoGoals.Where(g => g.List == list);

        private void DealYearTwoGoals()
        {
            Run.YearTwoGoals.Clear();
            if (Run.CurrentSelection is Theme first)
                Run.YearTwoGoals.AddRange(WeekGoals.Deal(Run.Seed, Run.WeekOfYear, first, Run, Town().Where(p => !FallingOut.IsApart(Run, p.Name)), WalnutsFound, FirstCardSlot));
            if (Run.SecondSelection is Theme second)
                Run.YearTwoGoals.AddRange(WeekGoals.Deal(Run.Seed, Run.WeekOfYear, second, Run, Town().Where(p => !FallingOut.IsApart(Run, p.Name)), WalnutsFound, SecondCardSlot, Run.YearTwoGoals.ToList()));
            _monitor.Log("Year 2: this week's goals: " + string.Join(", ",
                Run.YearTwoGoals.Select(g => $"{g.Kind} {g.Subject} {g.ItemId} {g.Due}".Replace("  ", " "))) + ".", LogLevel.Info);
        }

        /// <summary>The first morning of a Year 2 loop: nothing already here earns JP.</summary>
        private void StartYearTwoPay()
        {
            YearTwoPay.Start(Run, WalnutsFound, AllHearts());
            WalnutLog.Start(Run, TheLongestYear.Integration.WalnutsGone.Now());
        }

        /// <summary>Once a second: walnuts found pay at once, and goals reached tick on the quest.</summary>
        public void TickYearTwoWeek(uint ticks)
        {
            if (ticks % WeekCheckTicks != 0 || !Context.IsWorldReady || !Context.IsMainPlayer || !RunActivation.IsActive || !IsYearTwo
                || YearTwoRewind.Arriving || Game1.newDay) return;
            if (!YearTwoPay.HasStarted(Run)) StartYearTwoPay();
            WalnutLog.Look(Run, TheLongestYear.Integration.WalnutsGone.Now());
            PayWalnuts();
            if (WeekGoals.Check(Run, HeartsWith, WalnutsFound)) _questService?.OnItemDonated();
            TheLongestYear.Patches.SiteGlue.Look();
            if (Context.IsPlayerFree) TheLongestYear.Integration.QiTotem.GiveIfDue(Run);
            TheLongestYear.Integration.MorrisOnIsland.Tick(Run);
            TheLongestYear.Integration.WillysBoat.Tick(Run);
            if (Run.RevealedSites.Count + Run.StoppedSites.Count > 0) SeasonGate.Learn(_store.State, GatePart.Morris);
            TheLongestYear.Patches.ParrotJobGlue.SetPrices();
            TheLongestYear.Integration.WalnutFinder.Tick();
            TheLongestYear.Integration.SolvedPuzzles.Tick();
            AskForTeammate();
        }

        private void PayWalnuts()
            => Earn(JpSource.Walnuts, YearTwoPay.ForWalnuts(Run, WalnutsFound,
                ActiveEffectsProvider.ActiveBonus(YearTwoPay.WalnutsDouble), ActiveEffectsProvider.ActiveLiability(YearTwoPay.WalnutsUnpaid)));

        /// <summary>The night's pay, before the save: hearts gained, and a walnut found in the day's last second.</summary>
        private void PayYearTwoNight()
        {
            if (!IsYearTwo) return;
            WalnutLog.Look(Run, TheLongestYear.Integration.WalnutsGone.Now());
            PayWalnuts();
            if (WeekGoals.Check(Run, HeartsWith, WalnutsFound)) _questService?.OnItemDonated();
            TheLongestYear.Patches.SiteGlue.Look();
            Earn(JpSource.Hearts, YearTwoPay.ForHearts(Run, AllHearts()));
        }

        private string _teamHitLastNight;

        /// <summary>After the night's pay and before the save: the darkness takes hearts from a teammate.</summary>
        private void HitTeamTonight()
        {
            if (!IsYearTwo || Team.HitTonight(Run, HeartsWith) is not { } name) return;
            Friendship friendship = Game1.player.friendshipData[name];
            int before = friendship.Points;
            friendship.Points = Team.PointsAfterHit(name, before);
            if (FallingOutScript.IsWritten(name)) FallingOut.Begin(Run, name);
            else _teamHitLastNight = name;
            _monitor.Log($"Year 2: the darkness reached {name}, {before} -> {friendship.Points} friendship.", LogLevel.Info);
        }

        private void ShowTeamHit()
        {
            if (_teamHitLastNight is not { } name) return;
            _teamHitLastNight = null;
            Game1.addHUDMessage(new HUDMessage(Strings.Get("year2.team.hit", new Dictionary<string, string>
                { ["who"] = Game1.getCharacterFromName(name)?.displayName ?? name }), HUDMessage.error_type));
        }

        /// <summary>The Junimos are told who joins this season. The first time, the player learns what they ask for.</summary>
        public bool PickTeammate(string name)
        {
            if (!IsYearTwo || !Team.Pick(Run, name)) return false;
            SeasonGate.Learn(_store.State, GatePart.Friends);
            _monitor.Log($"Year 2: {name} joins the team ({string.Join(", ", Run.Team)}).", LogLevel.Info);
            return true;
        }

        /// <summary>Once the week's theme is picked, ask who joins this season. The Wizard is there already.</summary>
        private void AskForTeammate()
        {
            if (!Team.PickDue(Run) || Run.OfferPresentedWeek != Run.WeekOfYear || !Context.IsPlayerFree
                || Game1.player.freezePause > 0 || Game1.eventUp || Game1.farmEvent != null) return;   // freezePause: holding up a gift, its message still to come
            List<NPC> people = TheLongestYear.Integration.GrandpaShrineReadout.Town().Where(v => Team.CanPick(Run, v.Name))
                .Select(v => Game1.getCharacterFromName(v.Name)).Where(npc => npc is { CanSocialize: true })
                .OrderBy(npc => npc.displayName, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (people.Count == 0) return;
            IEnumerable<NPC> team = Run.Team.Prepend(Team.Free).Select(name => Game1.getCharacterFromName(name)).Where(npc => npc != null);
            Game1.activeClickableMenu = new TheLongestYear.UI.TeammatePickMenu(people, team, Game1.CurrentSeasonDisplayName.ToLower(), PickTeammate);
            _monitor.Log($"Opened the teammate pick ({Run.Season}, {people.Count} villagers).", LogLevel.Info);
        }

        public void PayParrotJob() => Earn(JpSource.ParrotJobs, YearTwoPay.ParrotJob);

        public void SiteStopped(CoreSeason site)
        {
            _monitor.Log($"Year 2: Joja is stopped at the {site} site.", LogLevel.Info);
            Game1.addHUDMessage(new HUDMessage(Strings.Get("year2.site.stopped"), HUDMessage.achievement_type));
            Earn(JpSource.Sites, YearTwoPay.Site);
        }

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
