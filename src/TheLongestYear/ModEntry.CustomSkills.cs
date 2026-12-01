using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Integration;

namespace TheLongestYear
{
    public partial class ModEntry
    {
        /// <summary>Read the skills SpaceCore reports on this save and give each its shrine keep rows
        /// (CustomSkillKeeps). Runs on every SaveLoaded, the rewind's reload included; a save without
        /// SpaceCore clears the rows a previous save added.</summary>
        private void LoadCustomSkillKeeps()
        {
            IReadOnlyList<CustomSkillEntry> entries = SpaceCoreSkillCatalog.Read(this.Helper.ModRegistry, this.Monitor);
            CustomSkillKeeps.SetCurrent(entries);
            UpgradeCatalog.SetCustomSkillRows(CustomSkillKeeps.Rows(entries));
        }
    
        /// <summary>Find the books other mods add in the loaded object data and give each its shrine
        /// keep row (CustomBookKeeps). Runs on every SaveLoaded; with no such book the rows a previous
        /// save added are cleared.</summary>
        private void LoadCustomBookKeeps()
        {
            IReadOnlyList<string> books = System.Array.Empty<string>();
            try
            {
                if (Game1.objectData != null)
                    books = CustomBookKeeps.Select(Game1.objectData.Select(o => new KeyValuePair<string, int>(o.Key, o.Value.Category)));
            }
            catch (System.Exception ex)
            {
                this.Monitor.Log($"Could not read other mods' books for the shrine keeps: {ex.Message}", LogLevel.Warn);
            }
            CustomBookKeeps.SetCurrent(books);
            UpgradeCatalog.SetCustomBookRows(CustomBookKeeps.Rows(books));
            if (books.Count > 0)
                this.Monitor.Log($"Shrine keeps added for {books.Count} book(s) from other mods: {string.Join(", ", books)}.", LogLevel.Trace);
        }

        /// <summary>tly_xp's SpaceCore part: each custom skill's level, XP, its kept level and which of
        /// its professions the player has; with "&lt;skillId&gt; &lt;amount&gt;", adds that XP first (debug).</summary>
        private void LogCustomSkillXp(Farmer p, string[] args)
        {
            ISpaceCoreApi api = this.Helper.ModRegistry.IsLoaded(CustomSkillReset.SpaceCoreModId)
                ? this.Helper.ModRegistry.GetApi<ISpaceCoreApi>(CustomSkillReset.SpaceCoreModId) : null;
            if (api == null)
            {
                this.Monitor.Log("tly_xp: no SpaceCore skills (SpaceCore not loaded).", LogLevel.Info);
                return;
            }
            if (args.Length >= 2 && int.TryParse(args[1], out int amount))
            {
                api.AddExperienceForCustomSkill(p, args[0], amount);
                this.Monitor.Log($"tly_xp: added {amount} XP to {args[0]}.", LogLevel.Info);
            }
            foreach (CustomSkillEntry entry in CustomSkillKeeps.Current)
            {
                string id = entry.Skill.SkillId;
                var professions = SpaceCoreProfessionIds(id).Where(x => p.professions.Contains(x.VanillaId)).Select(x => x.Id);
                this.Monitor.Log(
                    $"tly_xp: {id} level {api.GetLevelForCustomSkill(p, id)}, xp {api.GetExperienceForCustomSkill(p, id)}, " +
                    $"kept {CustomSkillKeeps.KeptLevel(_meta.State, entry)}, professions [{string.Join(", ", professions)}]",
                    LogLevel.Info);
            }
        }

        /// <summary>A SpaceCore skill's professions (its id and vanilla id), by reflection; empty when unreadable.</summary>
        private static IEnumerable<(string Id, int VanillaId)> SpaceCoreProfessionIds(string skillId)
        {
            var getSkill = HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("SpaceCore.Skills"), "GetSkill", new[] { typeof(string) });
            object skill = getSkill?.Invoke(null, new object[] { skillId });
            if (skill == null || HarmonyLib.AccessTools.Property(skill.GetType(), "Professions")?.GetValue(skill) is not System.Collections.IEnumerable list)
                yield break;
            foreach (object prof in list)
            {
                string id = HarmonyLib.AccessTools.Property(prof.GetType(), "Id")?.GetValue(prof) as string;
                object vanilla = HarmonyLib.AccessTools.Method(prof.GetType(), "GetVanillaId")?.Invoke(prof, null);
                if (id != null && vanilla is int v)
                    yield return (id, v);
            }
        }
    
        /// <summary>tly_dismiss on SpaceCore's level-up menu: on a profession chooser, add the left (or
        /// right) profession, run its immediate perk and close, exactly the steps its click code takes;
        /// otherwise just close it. Logs the skill, level and pick. False when the menu is unreadable.</summary>
        private bool PickSpaceCoreProfession(StardewValley.Menus.IClickableMenu menu, bool right)
        {
            var t = menu.GetType();
            object skill = HarmonyLib.AccessTools.Field(t, "currentSkill")?.GetValue(menu);
            object level = HarmonyLib.AccessTools.Field(t, "currentLevel")?.GetValue(menu);
            bool chooser = HarmonyLib.AccessTools.Field(t, "isProfessionChooser")?.GetValue(menu) is true;
            var choices = HarmonyLib.AccessTools.Field(t, "professionsToChoose")?.GetValue(menu) as List<int>;
            if (chooser && choices is { Count: 2 })
            {
                int pick = choices[right ? 1 : 0];
                Game1.player.professions.Add(pick);
                HarmonyLib.AccessTools.Method(t, "getImmediateProfessionPerk")?.Invoke(menu, new object[] { pick });
                HarmonyLib.AccessTools.Field(t, "isActive")?.SetValue(menu, false);
                HarmonyLib.AccessTools.Field(t, "informationUp")?.SetValue(menu, false);
                HarmonyLib.AccessTools.Field(t, "isProfessionChooser")?.SetValue(menu, false);
                this.Monitor.Log($"tly_dismiss: SkillLevelUpMenu {skill} level {level}: picked profession {pick} ({(right ? "right" : "left")}) of [{string.Join(",", choices)}].", LogLevel.Info);
                return true;
            }
            menu.exitThisMenu(playSound: false);
            this.Monitor.Log($"tly_dismiss: SkillLevelUpMenu {skill} level {level} (no profession choice) closed.", LogLevel.Info);
            return true;
        }
    }
}
