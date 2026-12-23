using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.Ending;

namespace TheLongestYear.Loop
{
    internal sealed partial class FarmerReset
    {
        /// <summary>A Year 2 loop starts from a farmer who has already lived a year, so a keep there only
        /// ever raises: skill levels, hearts, the ways in, and the recipes in the two books. Returns each skill raised,
        /// with the level it had, for the profession picks.</summary>
        internal static IReadOnlyList<(int Skill, int From, int To)> RaiseToKeeps(
            Farmer p, RunBaseline kept, IReadOnlyList<string> cookbook, IReadOnlyList<string> craftbook,
            IReadOnlyList<string> waysIn, IMonitor monitor)
        {
            var raised = new List<(int Skill, int From, int To)>();
            foreach ((int skill, int to) in kept.SkillLevels)
            {
                int from = p.GetUnmodifiedSkillLevel(skill);
                if (from >= to) continue;
                p.experiencePoints[skill] = Math.Max(p.experiencePoints[skill], Farmer.getBaseExperienceForLevel(to));
                SetSkillLevel(p, skill, to);
                // Vanilla's level-up screen adds these; levels 5 and 10 give a profession instead.
                if (skill == Farmer.combatSkill)
                    p.maxHealth += 5 * Enumerable.Range(from + 1, to - from).Count(level => level != 5 && level != 10);
                raised.Add((skill, from, to));
            }
            p.health = p.maxHealth;

            var hearts = new List<string>();
            foreach ((string name, int points) in kept.KeptHearts)
            {
                if (p.friendshipData.TryGetValue(name, out Friendship friendship))
                {
                    if (friendship.Points >= points) continue;
                    friendship.Points = points;
                }
                else
                    p.friendshipData[name] = new Friendship(points);
                hearts.Add($"{name} {points / AfterWinPowers.PointsPerHeart}");
            }

            foreach (string flag in waysIn) p.mailReceived.Add(flag);

            GrantBankedRecipes(p.cookingRecipes, cookbook);
            GrantBankedRecipes(p.craftingRecipes, craftbook);
            GrantLevelGatedRecipes(p);

            monitor.Log(
                $"Year 2 keeps: skills [{string.Join(", ", raised.Select(r => $"{Farmer.getSkillNameFromIndex(r.Skill)} {r.From} -> {r.To}"))}], " +
                $"hearts [{string.Join(", ", hearts)}], ways in [{string.Join(", ", waysIn)}], recipes in the books {cookbook.Count} and {craftbook.Count}.", LogLevel.Info);
            return raised;
        }

        /// <summary>A scene watched in any loop is not shown again, unless it hands something out or belongs
        /// to a friendship. Returns how many were marked.</summary>
        internal static int MarkSeenScenes(Farmer p, IEnumerable<string> seenEventsEver)
        {
            // Event-gating Phase 1: re-seed eventsSeen from the cross-loop "seen ever" memory rather
            // than leaving it wiped, so a scene the player already watched stays suppressed by
            // vanilla's own seen-check (the unconditional Clear() was the root cause of vanilla early
            // scenes replaying every loop). Replayable ids (furnace teach, Demetrius cave, …) are
            // excluded so they stay eligible to re-fire under EventGatingPolicy's finer gating.
            int reseeded = 0;
            foreach (string id in seenEventsEver)
            {
                // Replayable scenes (furnace/cave) and relationship/heart events stay eligible: the
                // former are re-gated by EventGatingPolicy, the latter must re-fire as the player
                // rebuilds friendships from zero each loop.
                // Replayable = the hardcoded vanilla ids (furnace/cave) OR any unlock-granting cutscene
                // the load-time scan flagged (mod teach/unlock scenes). Either way, don't re-mark it
                // seen, so it stays eligible to re-fire this loop.
                if (EventGatingTables.Default.IsReplayable(id)
                    || ReplayableEventScan.IsReplayable(id)) continue;
                if (RelationshipEventIndex.Contains(id)) continue;
                // Current-run hand-off ids (the CC completion ceremony the ending's Keep-playing
                // branch writes into eventsSeen) are never re-seeded: a fresh loop must not open with
                // vanilla's post-completion world on a zero-bundle board. Belt and braces with
                // RecordSeenEvents, which already keeps them out of SeenEventsEver.
                if (PostCompletionEvents.IsHandedOffOnly(id)) continue;
                if (p.eventsSeen.Contains(id)) continue;
                p.eventsSeen.Add(id);
                reseeded++;
            }
            return reseeded;
        }
    }
}
