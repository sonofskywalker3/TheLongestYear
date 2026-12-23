using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;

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
    }
}
