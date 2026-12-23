using System;
using System.Collections.Generic;
using HarmonyLib;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;
using StardewValley.Locations;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Patches;
using SObject = StardewValley.Object;

namespace TheLongestYear.Integration
{
    /// <summary>
    /// Mr. Qi's totem (<see cref="Descent"/>): it goes to the deepest 50th floor of the Skull Cavern reached
    /// this loop, as often as wanted. It looks like the game's desert totem and cannot be lost or thrown away.
    /// </summary>
    internal static class QiTotem
    {
        public const string Id = "TheLongestYear.QiTotem";
        private const string ObjectsAsset = "Data/Objects", DesertTotem = "261", KeptOnDeath = "prevent_loss_on_death", NotPlaceable = "not_placeable";
        private const int LastMineFloor = 120;

        public static void OnAssetRequested(object sender, AssetRequestedEventArgs e)
        {
            if (!e.NameWithoutLocale.IsEquivalentTo(ObjectsAsset)) return;
            e.Edit(asset =>
            {
                IDictionary<string, ObjectData> objects = asset.AsDictionary<string, ObjectData>().Data;
                if (!objects.TryGetValue(DesertTotem, out ObjectData look)) return;
                objects[Id] = new ObjectData
                {
                    Name = Id, DisplayName = Strings.Get("year2.totem.name"), Description = Strings.Get("year2.totem.desc"),
                    Type = look.Type, Category = look.Category, Texture = look.Texture, SpriteIndex = look.SpriteIndex,
                    Edibility = look.Edibility, Price = 0, CanBeGivenAsGift = false, CanBeTrashed = false, ExcludeFromShippingCollection = true,
                    ExcludeFromRandomSale = true, ContextTags = new List<string> { KeptOnDeath, NotPlaceable },
                };
            });
        }

        /// <summary>Handed over on the first 50th floor of the loop, or on its first morning when one is kept.</summary>
        internal static void GiveIfDue(RunState run)
        {
            if (!Descent.TotemDue(run)) return;
            run.QiTotemGiven = true;
            Game1.player.addItemByMenuIfNecessaryElseHoldUp(ItemRegistry.Create("(O)" + Id));
        }

        internal static int Floor => SiteGlue.Active is { } run ? Descent.TotemFloor(run.SkullFloor) : 0;

        internal static void Go() => Game1.enterMine(LastMineFloor + Floor);
    }

    // ReSharper disable InconsistentNaming - Harmony convention.
    // ReSharper disable UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
    [HarmonyPatch(typeof(SObject))]
    internal static class QiTotemPatches
    {
        private static readonly Action<SObject, Farmer> TotemWarp =
            AccessTools.MethodDelegate<Action<SObject, Farmer>>(AccessTools.Method(typeof(SObject), "totemWarp"));

        /// <returns>Never used up.</returns>
        [HarmonyPrefix, HarmonyPatch(nameof(SObject.performUseAction))]
        private static bool BeforeUse(SObject __instance, ref bool __result)
        {
            if (__instance.ItemId != QiTotem.Id) return true;
            __result = false;
            bool free = Game1.player.canMove && !Game1.eventUp && !Game1.isFestival() && !Game1.fadeToBlack
                && !Game1.player.swimming.Value && !Game1.player.bathingClothes.Value && !Game1.player.onBridge.Value;
            if (free && QiTotem.Floor > 0) TotemWarp(__instance, Game1.player);
            return false;
        }

        [HarmonyPostfix, HarmonyPatch("totemWarpForReal")]
        private static void AfterWarp(SObject __instance)
        {
            if (__instance.ItemId == QiTotem.Id) QiTotem.Go();
        }
    }
}
