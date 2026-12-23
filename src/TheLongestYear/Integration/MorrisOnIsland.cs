using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Patches;
using CoreSeason = TheLongestYear.Core.Season;

namespace TheLongestYear.Integration
{
    /// <summary>
    /// Year 2: Morris looks over the season's site by day (<see cref="MorrisTrust"/>). Where he stands depends
    /// only on the season and the hour, so it is the same in every loop. He moves while nobody is looking, and he is off
    /// the map before the night's save, which could not write him.
    /// </summary>
    internal static class MorrisOnIsland
    {
        private const int Arrives = 900, LeavesSite = 1700, Leaves = 2000, OpenTileSearch = 100;

        private readonly record struct Spot(string Map, Point Tile);

        /// <summary>Where the season's site has him by day. In Winter that is the door of the Skull Cavern.</summary>
        private static readonly IReadOnlyDictionary<CoreSeason, Spot> SiteSpots = new Dictionary<CoreSeason, Spot>
        {
            [Sites.Farm] = new("IslandWest", new Point(83, 42)),
            [Sites.Cove] = new("IslandSouthEast", new Point(24, 22)),
            [Sites.Volcano] = new("IslandNorth", new Point(40, 26)),
            [Sites.Cavern] = new("Desert", new Point(8, 10)),
        };

        /// <summary>Near the boat, where he spends the evening until it is time to go. Not in Winter.</summary>
        private static readonly Spot Dock = new("IslandSouth", new Point(21, 38));

        /// <summary>Sites whose reveal is told by meeting him there.</summary>
        private static readonly CoreSeason[] MetAtSite = { Sites.Farm };

        private static Morris _morris;

        internal static bool RevealDue(RunState run)
            => MetAtSite.Contains(run.Season) && Sites.Open(run, run.Season) && !run.RevealedSites.Contains(run.Season) && MorrisTrust.Meets(run, IsBuilt);

        private static bool IsBuilt(string job)
            => Game1.locations.OfType<IslandLocation>().SelectMany(l => l.parrotUpgradePerches)
                .Any(p => p.upgradeName.Value == job && p.currentState.Value == StardewValley.BellsAndWhistles.ParrotUpgradePerch.UpgradeState.Complete);

        /// <summary>Once a second: stand where this hour has him, unless the player would see him jump there.</summary>
        internal static void Tick(RunState run)
        {
            Spot? due = DueSpot(run);
            GameLocation from = _morris?.currentLocation, to = due is { } spot ? Game1.getLocationFromName(spot.Map) : null;
            bool there = from == to && from?.characters.Contains(_morris) == (to != null);
            if (there && (_morris == null || _morris.Post == due)) return;
            if (Game1.currentLocation == from && from != null || Game1.currentLocation == to && to != null) return;
            Remove();
            if (to == null) return;
            var morris = new Morris(due.Value);
            Vector2 tile = Utility.recursiveFindOpenTileForCharacter(morris, to, due.Value.Tile.ToVector2(), OpenTileSearch);
            if (tile == Vector2.Zero) return;
            morris.Position = tile * Game1.tileSize;
            morris.currentLocation = to;
            to.addCharacter(morris);
            _morris = morris;
        }

        internal static void Remove()
        {
            _morris?.currentLocation?.characters.Remove(_morris);
            _morris = null;
        }

        internal static string Describe() => _morris == null ? "not on the island"
            : $"{_morris.currentLocation.NameOrUniqueName} {_morris.TilePoint.X},{_morris.TilePoint.Y}";

        private static Spot? DueSpot(RunState run)
        {
            if (Game1.timeOfDay < Arrives || Game1.timeOfDay >= Leaves) return null;
            if (Game1.timeOfDay < LeavesSite) return SiteSpots[run.Season];
            return run.Season == Sites.Cavern ? null : Dock;
        }

        /// <summary>The character himself. No villager: no hearts, no gift tastes, no schedule, nothing on the social page.</summary>
        private sealed class Morris : NPC
        {
            private const string CharacterName = "Morris";
            private const string AskedOnce = "ask", ToldAfter = "after-";
            internal readonly Spot Post;

            public Morris(Spot post) : base(new AnimatedSprite("Characters\\" + CharacterName, 0, 16, 32), Vector2.Zero, Game1.down, CharacterName)
            {
                Post = post;
                Portrait = Game1.content.Load<Texture2D>("Portraits\\" + CharacterName);
                displayName = CharacterName;
                farmerPassesThrough = true;
            }

            // The game's loader needs one; nothing else calls it.
            public Morris() { }

            public override bool IsVillager => false;

            public override bool checkAction(Farmer who, GameLocation l)
            {
                if (SiteGlue.Active is not { } run || !who.CanMove) return false;
                faceTowardFarmerForPeriod(3000, 4, faceAway: false, who);
                if (Post == SiteSpots[run.Season] && RevealDue(run)) Reveal(run);
                else if (who.ActiveObject is { } held) Offered(run, who, held);
                else Talk(run);
                return true;
            }

            private void Reveal(RunState run)
            {
                run.RevealedSites.Add(run.Season);
                MorrisTrust.Talked(run, Game1.Date.TotalDays);
                Say(Strings.Get("year2.morris.meet"));
                Game1.afterDialogues = () => Game1.activeClickableMenu = new LetterViewerMenu(Strings.Get("year2.morris.note-farm"));
            }

            private void Offered(RunState run, Farmer who, StardewValley.Object held)
            {
                MorrisAnswer answer = MorrisTrust.Offer(run, held.QualifiedItemId);
                if (answer != MorrisAnswer.HandsBack) who.reduceActiveItemByOne();
                switch (answer)
                {
                    case MorrisAnswer.CallsItOff:
                        run.MorrisSaid.Add(ToldAfter + run.Season);
                        Say(Strings.Get("year2.morris.gift-farm"));
                        CoreSeason site = run.Season;
                        Game1.afterDialogues = () => SiteGlue.Stopped(site);
                        break;
                    case MorrisAnswer.Keeps:
                        Say(Strings.Get("year2.morris.keeps"));
                        break;
                    default:
                        Say(Strings.Get("year2.morris.hands-back"));
                        break;
                }
            }

            private void Talk(RunState run)
            {
                bool first = MorrisTrust.Talked(run, Game1.Date.TotalDays);
                if (run.StoppedSites.Contains(Sites.Farm) && Once(run, ToldAfter + Sites.Farm)) Say(Strings.Get("year2.morris.after-farm"));
                else if (first && Once(run, AskedOnce)) Ask();
                else Say(Strings.Get("year2.morris.hint", new Dictionary<string, string>
                    { ["dish"] = ItemRegistry.GetDataOrErrorItem(MorrisTrust.Wants(run.WeekOfYear)[0]).DisplayName }));
            }

            private static bool Once(RunState run, string line)
            {
                if (run.MorrisSaid.Contains(line)) return false;
                run.MorrisSaid.Add(line);
                return true;
            }

            /// <summary>The empty quick replies leave the answer to <see cref="Answered"/>.</summary>
            private void Ask()
            {
                string q = $"$y '{Strings.Get("year2.morris.ask")}_{Strings.Get("year2.morris.ask-burn")}_ _{Strings.Get("year2.morris.ask-right")}_ _{Strings.Get("year2.morris.ask-free")}_ '";
                setNewDialogue(new Dialogue(this, null, q) { answerQuestionBehavior = Answered });
                Game1.drawDialogue(this);
            }

            private bool Answered(int index)
            {
                const int burn = 0, right = 1;
                if (SiteGlue.Active is not { } run) return true;
                MorrisTrust.Replied(run, respected: index != burn);
                Say(index switch
                {
                    burn => Strings.Get("year2.morris.reply-burn"),
                    right => Strings.Get("year2.morris.reply-right"),
                    _ => Strings.Get("year2.morris.reply-free"),
                });
                return false;
            }

            private void Say(string line)
            {
                CurrentDialogue.Clear();
                setNewDialogue(new Dialogue(this, null, line));
                Game1.drawDialogue(this);
            }
        }
    }
}
