using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Locations;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Integration;

namespace TheLongestYear.Patches
{
    /// <summary>
    /// Year 2: the walnuts hire the parrot, and it builds when it has its supplies
    /// (<see cref="ParrotJobs"/>). Everything is said and handed over at the perch; the building itself is
    /// the game's own.
    /// </summary>
    internal static class ParrotJobGlue
    {
        private const string QuestionPrefix = "TLYParrot_", NotNow = "Leave";
        private const double BalloonSeconds = 2;

        internal static IMonitor Monitor;
        internal static Func<RunState> Run = () => null;
        internal static Func<MetaState> Meta = () => null;
        internal static Func<DifficultyProfile> Difficulty = () => new DifficultyProfile();

        /// <summary>A job has all its supplies: it pays its JP.</summary>
        internal static Action Finished = () => { };

        /// <summary>The jobs this farm keeps, standing on the first morning. Their mail is already there.</summary>
        internal static void BuildKept(MetaState state)
        {
            foreach (ParrotKeep keep in ParrotKeeps.Bought(state))
                switch (keep.Job)
                {
                    case "Turtle": Island<IslandSouth>().westernTurtleMoved.Value = true; break;
                    case "Resort": Island<IslandSouth>().resortRestored.Value = true; break;
                    case "Bridge": Island<IslandNorth>().bridgeFixed.Value = true; break;
                    case "Trader": Island<IslandNorth>().traderActivated.Value = true; break;
                    case "House": Island<IslandWest>().farmhouseRestored.Value = true; break;
                    case "House_Mailbox": Island<IslandWest>().farmhouseMailbox.Value = true; break;
                    case "Obelisk": Island<IslandWest>().farmObelisk.Value = true; break;
                    case "ParrotPlatforms": Game1.netWorldState.Value.ParrotPlatformsUnlocked = true; break;
                    // The volcano is built anew at each visit and reads the mail.
                }
            foreach (IslandLocation island in Game1.locations.OfType<IslandLocation>())
                foreach (ParrotUpgradePerch perch in island.parrotUpgradePerches)
                    perch.UpdateCompletionStatus();
        }

        /// <summary>Every perch asks what this farm pays, the volcano's too.</summary>
        internal static void SetPrices()
        {
            if (!GrandpaShrineReadout.Active) return;
            foreach (ParrotUpgradePerch perch in Game1.locations.OfType<IslandLocation>().Concat(VolcanoDungeon.activeLevels).SelectMany(l => l.parrotUpgradePerches))
                if (ParrotKeeps.All.FirstOrDefault(k => k.Job == perch.upgradeName.Value) is { } job)
                    perch.requiredNuts.Value = ParrotKeeps.Price(job, Meta());
        }

        private static T Island<T>() where T : IslandLocation => Game1.locations.OfType<T>().First();

        /// <summary>The run, when this perch asks for supplies on this farm; otherwise null.</summary>
        internal static RunState RunFor(ParrotUpgradePerch perch)
            => GrandpaShrineReadout.Active && ParrotJobs.All.ContainsKey(perch.upgradeName.Value) ? Run() : null;

        /// <summary>The walnuts are paid: the parrot takes the job and says what it needs.</summary>
        internal static void Hire(ParrotUpgradePerch perch, RunState run)
        {
            string job = perch.upgradeName.Value;
            if (Game1.netWorldState.Value.GoldenWalnuts < perch.requiredNuts.Value)
            {
                perch.ShowInsufficientNuts();
                return;
            }
            Game1.netWorldState.Value.GoldenWalnuts -= perch.requiredNuts.Value;
            ParrotJobs.Hire(run, job, perch.requiredNuts.Value, Difficulty());
            Game1.playSound("eat");
            Monitor.Log($"Year 2: parrot job {job} hired for {perch.requiredNuts.Value} walnut(s).", LogLevel.Info);
            Ask(perch, run);
        }

        /// <summary>The parrot's list, and which of it to hand over now.</summary>
        internal static void Ask(ParrotUpgradePerch perch, RunState run)
        {
            string job = perch.upgradeName.Value;
            perch.squawkTime = perch.shakeTime = perch.costShakeTime = 0.5f;
            Game1.playSound("parrot_squawk");
            string left = ParrotJobs.Left(run, job).ToString();
            IReadOnlyList<ParrotSupply> offer = Carried(run, job);
            if (offer.Count == 0)
            {
                Game1.drawObjectDialogue(Strings.Get("year2.parrot.needs", new Dictionary<string, string> { ["count"] = left, ["list"] = string.Join(", ", ParrotJobs.Open(run, job).Select(Name)) }));
                return;
            }
            // Up to seven supplies are buttons here, and the box is then as tall as a small window. So the
            // question names only what is not a button, and the walnut counter does not cover it.
            Game1.specialCurrencyDisplay?.HideCurrency("walnuts", true);
            List<ParrotSupply> missing = ParrotJobs.Open(run, job).Except(offer).ToList();
            string text = missing.Count == 0
                ? Strings.Get("year2.parrot.pick", new Dictionary<string, string> { ["count"] = left })
                : Strings.Get("year2.parrot.pick-short", new Dictionary<string, string> { ["count"] = left, ["list"] = string.Join(", ", missing.Select(Name)) });
            GameLocation where = perch.locationRef.Value;
            where.createQuestionDialogue(text,
                offer.Select(s => new Response(s.ItemId, Strings.Get("year2.parrot.give", new Dictionary<string, string> { ["item"] = Name(s) })))
                    .Append(new Response(NotNow, Strings.Get("year2.parrot.not-now"))).ToArray(),
                QuestionPrefix + job);
        }

        internal static bool IsAnswerTo(ParrotUpgradePerch perch, Response answer)
            => answer != null && answer.responseKey != NotNow && Game1.currentLocation?.lastQuestionKey == QuestionPrefix + perch.upgradeName.Value;

        internal static void Give(ParrotUpgradePerch perch, RunState run, string itemId)
        {
            string job = perch.upgradeName.Value;
            ParrotSupply given = Carried(run, job).FirstOrDefault(s => s.ItemId == itemId);
            if (given.ItemId == null) return;
            Game1.player.Items.ReduceId(given.ItemId, given.Count);
            ParrotJobs.Give(run, job, given);
            bool ready = ParrotJobs.IsFilled(run, job);
            Monitor.Log($"Year 2: parrot job {job} given {given.Count} {given.ItemId}{(ready ? ", building" : "")}.", LogLevel.Info);
            if (ready)
            {
                Finished();
                Build(perch);
            }
            else Game1.playSound("eat");
        }

        /// <summary>The game's own building scene, under the lock it holds for it.</summary>
        internal static void Build(ParrotUpgradePerch perch)
            => perch.upgradeMutex.RequestLock(perch.StartAnimation);

        /// <summary>A hired parrot's balloon shows what it takes, one supply after another, not walnuts.</summary>
        internal static void DrawNeed(ParrotUpgradePerch perch, RunState run, SpriteBatch b)
        {
            if (!perch.parrotPresent || !perch.isPlayerNearby || !perch.IsAvailable(use_cached_value: true)) return;
            IReadOnlyList<ParrotSupply> open = ParrotJobs.Open(run, perch.upgradeName.Value);
            if (open.Count == 0) return;
            ParrotSupply need = open[(int)(Game1.currentGameTime.TotalGameTime.TotalSeconds / BalloonSeconds) % open.Count];
            Vector2 tile = Utility.PointToVector2(perch.tilePosition.Value);
            float layer = tile.Y * 64f / 10000f;
            Vector2 shake = perch.costShakeTime > 0f
                ? new Vector2(Utility.RandomFloat(-0.5f, 0.5f), Utility.RandomFloat(-0.5f, 0.5f)) * 4f : Vector2.Zero;
            // The game's own balloon, at the game's own place.
            b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, new Vector2(tile.X * 64f, tile.Y * 64f - 216f)) + shake,
                new Rectangle(141, 465, 20, 24), Color.White * 0.75f, 0f, Vector2.Zero, 4f, SpriteEffects.None, layer + 1E-06f);
            Vector2 at = Game1.GlobalToLocal(Game1.viewport, new Vector2(tile.X * 64f + 40f, tile.Y * 64f - 176f)) + shake;
            var data = ItemRegistry.GetDataOrErrorItem(need.ItemId);
            b.Draw(data.GetTexture(), at, data.GetSourceRect(), Color.White, 0f, new Vector2(8f, 8f), 4f, SpriteEffects.None, layer + 1E-05f);
            Utility.drawTinyDigits(need.Count, b,
                at + new Vector2(64 - Utility.getWidthOfTinyDigitString(need.Count, 3f) + 3f - 32f, 16f), 3f, 1f, Color.White);
        }

        private static IReadOnlyList<ParrotSupply> Carried(RunState run, string job)
            => ParrotJobs.Offer(run, job, id => Game1.player.Items.CountId(id));

        private static string Name(ParrotSupply s) => $"{s.Count} {ItemRegistry.GetDataOrErrorItem(s.ItemId).DisplayName}";
    }

    /// <summary>The chat command that recounts walnuts takes off the game's price of what stands. A hired
    /// parrot has built nothing yet, a kept job cost nothing this loop, and prices can be lower here, so in
    /// Year 2 what is left is worked out from the walnuts found.</summary>
    [HarmonyPatch(typeof(Game1), nameof(Game1.RecountWalnuts))]
    internal static class ParrotJobRecountPatch
    {
        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPostfix]
        private static void AfterRecount()
        {
            if (!GrandpaShrineReadout.Active || ParrotJobGlue.Run() is not { } run || Game1.netWorldState.Value.ActivatedGoldenParrot) return;
            Game1.netWorldState.Value.GoldenWalnuts = Math.Max(0, Game1.netWorldState.Value.GoldenWalnutsFound
                - ParrotKeeps.WalnutsPaid(ParrotJobGlue.Meta(), Game1.MasterPlayer.hasOrWillReceiveMail) - ParrotJobs.WalnutsInHand(run));
        }
    }

    // ReSharper disable InconsistentNaming - Harmony convention.
    // ReSharper disable UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
    [HarmonyPatch(typeof(ParrotUpgradePerch))]
    internal static class ParrotJobPatches
    {
        /// <summary>A parrot already hired talks about its supplies, not its price.</summary>
        [HarmonyPrefix, HarmonyPatch(nameof(ParrotUpgradePerch.CheckAction))]
        private static bool BeforeCheckAction(ParrotUpgradePerch __instance, xTile.Dimensions.Location tile_location, ref bool __result)
        {
            if (ParrotJobGlue.RunFor(__instance) is not { } run || !ParrotJobs.IsHired(run, __instance.upgradeName.Value)) return true;
            if (!__instance.IsAtTile(tile_location.X, tile_location.Y) || !__instance.IsAvailable()) return true;
            // Given everything, but the game was left before the birds had finished.
            if (ParrotJobs.IsFilled(run, __instance.upgradeName.Value)) ParrotJobGlue.Build(__instance);
            else ParrotJobGlue.Ask(__instance, run);
            __result = true;
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(nameof(ParrotUpgradePerch.AttemptConstruction))]
        private static bool BeforeAttemptConstruction(ParrotUpgradePerch __instance)
        {
            if (ParrotJobGlue.RunFor(__instance) is not { } run) return true;
            ParrotJobGlue.Hire(__instance, run);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(nameof(ParrotUpgradePerch.AnswerQuestion))]
        private static bool BeforeAnswerQuestion(ParrotUpgradePerch __instance, Response answer, ref bool __result)
        {
            if (ParrotJobGlue.RunFor(__instance) is not { } run || !ParrotJobGlue.IsAnswerTo(__instance, answer)) return true;
            ParrotJobGlue.Give(__instance, run, answer.responseKey);
            __result = true;
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(nameof(ParrotUpgradePerch.DrawAboveAlwaysFrontLayer))]
        private static bool BeforeDrawBalloon(ParrotUpgradePerch __instance, SpriteBatch b)
        {
            if (__instance.currentState.Value != ParrotUpgradePerch.UpgradeState.Idle
                || ParrotJobGlue.RunFor(__instance) is not { } run || !ParrotJobs.IsHired(run, __instance.upgradeName.Value)) return true;
            ParrotJobGlue.DrawNeed(__instance, run, b);
            return false;
        }
    }
}
