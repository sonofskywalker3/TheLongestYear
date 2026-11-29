using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// The profession re-pick for kept custom skills (CustomSkillKeeps), the twin of
    /// <see cref="ProfessionPickerScheduler"/>: the rewind clears every profession, and a kept skill
    /// re-opens SpaceCore's own level-up menu for each level up to the kept one that offers a pick,
    /// lowest first (the level 10 pick needs the level 5 one, and the menu reads that on first show).
    ///
    /// SpaceCore also pushes these menus itself on DayStarted when a skill at 5+ has no profession, but
    /// only for some skills (its loop stops at the first skill at level 0) and higher levels first.
    /// It does that after the rebuilt world loads and again after the post-rewind save, and the pickers
    /// here go out with the vanilla ones (CompleteReset) at a time that is not fixed against either. So
    /// from the rewind until ours are all closed, any SpaceCore menu for a skill handled here is taken
    /// off the stack (or off the screen) every tick: one ordered picker per level, never two.
    ///
    /// Static, because the services are rebuilt on the SaveLoaded after the rewind. Host only like the
    /// rest of the rewind. Fail open: a SpaceCore change only costs the re-pick (logged).
    /// </summary>
    internal static class CustomSkillPickers
    {
        private const string MenuTypeName = "SpaceCore.Interface.SkillLevelUpMenu";

        private static readonly List<(string Skill, int Level)> _pending = new();
        private static readonly List<IClickableMenu> _ours = new();
        private static readonly HashSet<string> _skills = new(StringComparer.OrdinalIgnoreCase);
        private static IReadOnlyDictionary<string, int> _keptLevels = new Dictionary<string, int>();
        private static IMonitor _monitor;

        // Recipe unlock fields (Data/CookingRecipes 3, Data/CraftingRecipes 4), as FarmerReset reads them.
        private const int CookingUnlockField = 3;
        private const int CraftingUnlockField = 4;

        /// <summary>At the rewind: queue the pickers each kept custom skill re-opens.</summary>
        public static void Queue(MetaState meta, IEnumerable<CustomSkillEntry> entries, IMonitor monitor)
        {
            Clear();
            _monitor = monitor;
            _keptLevels = CustomSkillKeeps.KeptLevels(meta, entries);
            foreach (CustomSkillEntry entry in entries)
            {
                int kept = CustomSkillKeeps.KeptLevel(meta, entry);
                foreach (int level in CustomSkillKeeps.PickerLevels(entry, kept))
                    _pending.Add((entry.Skill.SkillId, level));
            }
            foreach (var (skill, _) in _pending)
                _skills.Add(skill);
            if (_pending.Count > 0)
                monitor.Log($"Custom skill pickers queued: {string.Join(", ", _pending.Select(p => $"{p.Skill} {p.Level}"))}.", LogLevel.Info);
        }

        /// <summary>With the vanilla pickers: put the queued menus on the end-of-night stack, the
        /// first skill's lowest level on top. Game1 shows them as soon as no other menu is up.</summary>
        public static int Push()
        {
            if (_pending.Count == 0)
                return 0;
            var pickers = new List<(string Skill, int Level)>(_pending);
            _pending.Clear();
            try
            {
                Type type = AccessTools.TypeByName(MenuTypeName);
                ConstructorInfo ctor = type == null ? null : AccessTools.Constructor(type, new[] { typeof(string), typeof(int) });
                if (ctor == null)
                {
                    _monitor?.Log("Custom skill pickers: SpaceCore's level-up menu was not found; no re-pick this loop.", LogLevel.Warn);
                    Clear();
                    return 0;
                }
                // The menu's constructor grants recipes for its level by substring ("10" contains
                // "1") at any level not divisible by 5, so a pick at level 1 could hand out level-10
                // recipes. Anything it adds that the kept levels do not unlock is taken back.
                var cookingBefore = new HashSet<string>(Game1.player.cookingRecipes.Keys);
                var craftingBefore = new HashSet<string>(Game1.player.craftingRecipes.Keys);
                for (int i = pickers.Count - 1; i >= 0; i--)
                {
                    var menu = (IClickableMenu)ctor.Invoke(new object[] { pickers[i].Skill, pickers[i].Level });
                    Game1.endOfNightMenus.Push(menu);
                    _ours.Add(menu);
                }
                int removed = RemoveUnearnedRecipes(Game1.player.cookingRecipes, cookingBefore, CraftingRecipe.cookingRecipes, CookingUnlockField)
                    + RemoveUnearnedRecipes(Game1.player.craftingRecipes, craftingBefore, CraftingRecipe.craftingRecipes, CraftingUnlockField);
                if (removed > 0)
                    _monitor?.Log($"Custom skill pickers: took back {removed} recipe(s) SpaceCore's menu granted above the kept level.", LogLevel.Info);
                _monitor?.Log($"Custom skill pickers: queued {pickers.Count} profession picker menu(s).", LogLevel.Info);
                return pickers.Count;
            }
            catch (Exception ex)
            {
                _monitor?.Log($"Custom skill pickers: could not open SpaceCore's level-up menus: {ex}", LogLevel.Warn);
                Clear();
                return 0;
            }
        }

        /// <summary>Every tick while pickers are queued or open: drop SpaceCore's own copies for the
        /// same skills, and finish once all of ours have been shown and closed.</summary>
        public static void Tick()
        {
            if (_skills.Count == 0)
                return;
            try
            {
                if (Game1.endOfNightMenus.Any(IsForeignCopy))
                {
                    var kept = Game1.endOfNightMenus.Reverse().Where(m => !IsForeignCopy(m)).ToList();
                    int dropped = Game1.endOfNightMenus.Count - kept.Count;
                    Game1.endOfNightMenus.Clear();
                    foreach (IClickableMenu m in kept)
                        Game1.endOfNightMenus.Push(m);
                    _monitor?.Log($"Custom skill pickers: dropped {dropped} duplicate SpaceCore level-up menu(s).", LogLevel.Trace);
                }
                if (IsForeignCopy(Game1.activeClickableMenu))
                {
                    _monitor?.Log("Custom skill pickers: closed a duplicate SpaceCore level-up menu.", LogLevel.Trace);
                    Game1.activeClickableMenu = null;
                }
                if (_pending.Count == 0)
                {
                    _ours.RemoveAll(m => !ReferenceEquals(Game1.activeClickableMenu, m) && !Game1.endOfNightMenus.Contains(m));
                    if (_ours.Count == 0)
                        Clear();
                }
            }
            catch (Exception ex)
            {
                _monitor?.Log($"Custom skill pickers: duplicate check failed; stopped watching. {ex.Message}", LogLevel.Warn);
                Clear();
            }
        }

        private static int RemoveUnearnedRecipes(
            StardewValley.Network.NetStringDictionary<int, Netcode.NetInt> known, HashSet<string> before,
            Dictionary<string, string> data, int unlockField)
        {
            var added = known.Keys.Where(k => !before.Contains(k)).ToList();
            int removed = 0;
            foreach (string key in added)
            {
                data.TryGetValue(key, out string raw);
                if (CustomSkillKeeps.MeetsRecipeUnlock(raw, unlockField, _keptLevels))
                    continue;
                known.Remove(key);
                removed++;
            }
            return removed;
        }

        public static void Clear()
        {
            _keptLevels = new Dictionary<string, int>();
            _pending.Clear();
            _ours.Clear();
            _skills.Clear();
        }

        private static bool IsForeignCopy(IClickableMenu menu)
        {
            if (menu == null || menu.GetType().FullName != MenuTypeName || _ours.Contains(menu))
                return false;
            return AccessTools.Field(menu.GetType(), "currentSkill")?.GetValue(menu) is string skill && _skills.Contains(skill);
        }
    }
}
