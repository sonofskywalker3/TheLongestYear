using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Tools;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>Keep Your Backpack: what the farmer carries comes through the rewind in the same slots,
    /// tools included, and the backpack keeps its size. Quest items stay behind, since their quests do.
    /// The rewind first hands out the loop's normal tools to an empty bag (FarmerReset); this then puts
    /// the old bag back and keeps the better of each pair.</summary>
    internal static class BackpackKeep
    {
        internal sealed record Snapshot(int MaxItems, IReadOnlyList<(int Slot, Item Item)> Items);

        private const string GoldenScythe = "(W)53";
        private const string IridiumScythe = "(W)66";

        internal static Snapshot Capture(Farmer p)
        {
            if (!AfterWinLive.On(AfterWinPowers.KeepBackpack)) return null;
            var items = new List<(int, Item)>();
            for (int i = 0; i < p.Items.Count; i++)
                if (p.Items[i] is Item item && item is not StardewValley.Object { questItem: { Value: true } })
                    items.Add((i, item));
            return new Snapshot(p.MaxItems, items);
        }

        internal static void Restore(Snapshot kept, Farmer p, JunimoStashService stash, IMonitor monitor)
        {
            if (kept == null) return;
            List<Item> granted = p.Items.Where(i => i != null).ToList();
            p.MaxItems = System.Math.Max(p.MaxItems, kept.MaxItems);
            while (p.Items.Count < p.MaxItems) p.Items.Add(null);
            for (int i = 0; i < p.Items.Count; i++) p.Items[i] = null;
            foreach ((int slot, Item item) in kept.Items)
            {
                if (slot < p.Items.Count) p.Items[slot] = item;
                else stash?.DepositOrDropBesideStash(item, "the kept backpack has no slot for it");
            }

            foreach (Item item in granted)
            {
                // One tool of each kind: the better one stays. Anything else is simply added.
                int same = item is Tool ? IndexOfSameKind(p, item) : -1;
                if (same >= 0)
                {
                    if (Level(item) > Level(p.Items[same])) p.Items[same] = item;
                    continue;
                }
                Item left = p.addItemToInventory(item);
                if (left != null) stash?.DepositOrDropBesideStash(left, "the kept backpack is full");
            }
            monitor.Log($"Reset: Keep Your Backpack brought {kept.Items.Count} stack(s) along ({p.MaxItems} slots).", LogLevel.Info);
        }

        private static int IndexOfSameKind(Farmer p, Item item)
        {
            // With two of a kind in the bag (two rods), the best one is the one to compare with.
            string kind = Kind(item);
            int best = -1;
            for (int i = 0; i < p.Items.Count; i++)
                if (p.Items[i] != null && Kind(p.Items[i]) == kind && (best < 0 || Level(p.Items[i]) > Level(p.Items[best])))
                    best = i;
            return best;
        }

        private static string Kind(Item item) => item switch
        {
            MeleeWeapon w when w.isScythe() => "scythe",
            Hoe or Pickaxe or Axe or WateringCan or FishingRod => item.GetType().Name,
            _ => item.QualifiedItemId,
        };

        private static int Level(Item item) => item switch
        {
            MeleeWeapon => item.QualifiedItemId == IridiumScythe ? 2 : item.QualifiedItemId == GoldenScythe ? 1 : 0,
            Tool tool => tool.UpgradeLevel,
            _ => 0,
        };
    }
}
