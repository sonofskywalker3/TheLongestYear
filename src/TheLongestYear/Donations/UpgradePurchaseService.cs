using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;

namespace TheLongestYear.Donations
{
    /// <summary>
    /// Mod-side wrapper around <see cref="UpgradePurchase.TryPurchase"/>: logs, plays a sound on
    /// success, and exposes the result so the menu can update its row state. Keeps the Core rule
    /// pure and game-agnostic.
    /// </summary>
    internal sealed class UpgradePurchaseService
    {
        private readonly IMonitor _monitor;
        private readonly MetaStore _store;
        private readonly GameplayConfig _config;

        public UpgradePurchaseService(IMonitor monitor, MetaStore store, GameplayConfig config)
        {
            _monitor = monitor;
            _store = store;
            _config = config;
        }

        /// <summary>The run's stamped shrine-price factor. Read per call, not cached: a reset
        /// re-stamps the profile mid-session.</summary>
        public double PriceFactor => AfterWinPowers.PriceFactor(_store.State, _store.State.EffectiveDifficulty(_config).ShrinePriceFactor);

        /// <summary>What this upgrade actually costs at the current difficulty. The menus use the
        /// same helper, so the shown price and the charged price are the same number.</summary>
        public long EffectiveCost(UpgradeDefinition definition)
            => UpgradePricing.EffectiveCost(definition, PriceFactor, _store.State);

        /// <summary>Fires with the upgrade id after a successful purchase (wired by ModEntry for
        /// upgrades whose effect needs a live refresh, e.g. a Data/Shops cache invalidation).</summary>
        public System.Action<string> Purchased;

        /// <summary>Runs the live purchase hooks for an upgrade granted outside this service (a
        /// focus card), so it takes effect the same way a shrine purchase does.</summary>
        public void NotifyPurchased(string id) => RunPurchaseHooks(id);

        // The rewind shrine's visit (Jeff, 2026-11-24): what is bought there only records, and takes
        // effect when the shrine closes and the rewind follows. Nothing has happened in the world
        // until then, so "Undo all" is a plain refund of the whole visit. The win shrine keeps the
        // immediate effects: "Keep playing this year" has no rewind after it.
        private ShrineVisit _visit;
        private readonly System.Collections.Generic.List<string> _heldHooks = new();

        /// <summary>The rewind shrine opened: start holding purchase effects and remember the state
        /// "Undo all" returns to.</summary>
        public void BeginRewindVisit()
        {
            _heldHooks.Clear();
            _visit = ShrineVisit.Begin(_store.State, _store.Run?.FocusHands);
        }

        /// <summary>The shrine closed: run the held effects for what is still owned. Safe to call
        /// with no visit open.</summary>
        public void EndVisit()
        {
            if (_visit == null)
                return;
            _visit = null;
            var held = new System.Collections.Generic.List<string>(_heldHooks);
            _heldHooks.Clear();
            foreach (string id in System.Linq.Enumerable.Distinct(held))
                if (_store.State.HasUpgrade(id))
                    Purchased?.Invoke(id);
        }

        public bool CanUndoAll => _visit != null && _visit.HasPurchases(_store.State);

        /// <summary>The JP "Undo all" would return right now.</summary>
        public long UndoAllRefund => _visit == null ? 0 : _visit.RefundNow(_store.State);

        /// <summary>Take back everything bought this visit: upgrades, focus cards and banishes. Returns
        /// the JP refunded, or -1 when there was nothing to undo.</summary>
        public long UndoAll()
        {
            if (!CanUndoAll)
                return -1;
            var bought = _visit.Bought(_store.State);
            long refunded = _visit.UndoAll(_store.State);
            _heldHooks.Clear();
            Game1.playSound("coin");
            _monitor.Log($"Undo all at the rewind shrine: refunded {refunded} JP" +
                (bought.Count > 0 ? $", took back {string.Join(", ", bought)}" : "") +
                $". JP {_store.State.JunimoPoints}.", LogLevel.Info);
            return refunded;
        }

        private void RunPurchaseHooks(string id)
        {
            if (_visit != null) _heldHooks.Add(id);
            else Purchased?.Invoke(id);
        }

        /// <summary>Attempt to buy by id. Returns the rule's result so the caller can react.</summary>
        public UpgradePurchase.PurchaseResult TryPurchase(string upgradeId)
        {
            UpgradeDefinition def = UpgradeCatalog.TryGet(upgradeId);
            // Price BEFORE the buy: a Gifts of the Junimos row climbs the ladder the moment it is owned.
            long charged = def == null ? 0 : EffectiveCost(def);
            UpgradePurchase.PurchaseResult result = UpgradePurchase.TryPurchase(_store.State, def, PriceFactor);
            LogResult(upgradeId, def, result, charged);
            if (result == UpgradePurchase.PurchaseResult.Success)
                RunPurchaseHooks(def.Id);
            return result;
        }

        /// <summary>What the next banish costs at the current difficulty (shown and charged).</summary>
        public long BanishCost() => BanishLadder.NextCost(_store.State, PriceFactor);

        /// <summary>Buy a banish for the next board (<see cref="BanishRules.Buy"/>).</summary>
        public BanishRules.BuyResult TryBanish(BanishKind kind, string key, string label)
        {
            // Host only, like the shrine's banish rows: MetaState is the host's.
            if (!Context.IsMainPlayer)
            {
                _monitor.Log("Banish refused: only the host can banish.", LogLevel.Debug);
                return BanishRules.BuyResult.Invalid;
            }
            long cost = BanishCost();
            BanishRules.BuyResult result = BanishRules.Buy(_store.State, kind, key, label, PriceFactor);
            if (result == BanishRules.BuyResult.Bought)
                Game1.playSound("purchase");
            _monitor.Log(
                $"Banish {kind} '{key}' ({label}): {result}" +
                (result == BanishRules.BuyResult.Bought ? $" for {cost} JP" : $" (costs {cost} JP)") +
                $". JP {_store.State.JunimoPoints}, pending {_store.State.PendingBanishes.Count}.",
                result == BanishRules.BuyResult.Bought ? LogLevel.Info : LogLevel.Debug);
            return result;
        }

        /// <summary>Take back a banish bought this visit; logs and returns the refund.</summary>
        public long CancelBanish(int index)
        {
            if (!Context.IsMainPlayer)
            {
                _monitor.Log("Banish take-back refused: only the host can banish.", LogLevel.Debug);
                return 0;
            }
            string what = index >= 0 && index < _store.State.PendingBanishes.Count
                ? $"{_store.State.PendingBanishes[index].Kind} '{_store.State.PendingBanishes[index].Key}'"
                : "(none)";
            long refund = BanishRules.Cancel(_store.State, index, PriceFactor);
            if (refund > 0) Game1.playSound("coin");
            _monitor.Log($"Banish {what} taken back: refunded {refund} JP. JP {_store.State.JunimoPoints}.", LogLevel.Info);
            return refund;
        }

        private void LogResult(string requestedId, UpgradeDefinition def, UpgradePurchase.PurchaseResult result, long charged)
        {
            switch (result)
            {
                case UpgradePurchase.PurchaseResult.Success:
                    Game1.playSound("purchase");
                    _monitor.Log(
                        $"Purchased '{def.Id}' ({def.DisplayName}) for {charged} JP. " +
                        $"JP remaining: {_store.State.JunimoPoints}.",
                        LogLevel.Info);
                    break;
                case UpgradePurchase.PurchaseResult.NotInCatalog:
                    _monitor.Log($"Cannot purchase '{requestedId}': not in catalog.", LogLevel.Warn);
                    break;
                case UpgradePurchase.PurchaseResult.AlreadyOwned:
                    _monitor.Log($"Cannot purchase '{def.Id}': already owned.", LogLevel.Info);
                    break;
                case UpgradePurchase.PurchaseResult.PrerequisiteMissing:
                    _monitor.Log($"Cannot purchase '{def.Id}': requires '{def.PrerequisiteId}' first.", LogLevel.Info);
                    break;
                case UpgradePurchase.PurchaseResult.NotEnoughJp:
                    _monitor.Log(
                        $"Cannot purchase '{def.Id}': costs {EffectiveCost(def)} JP, you have {_store.State.JunimoPoints}.",
                        LogLevel.Info);
                    break;
                case UpgradePurchase.PurchaseResult.MetaRequirementMissing:
                    _monitor.Log(
                        $"Cannot purchase '{def.Id}': meta-requirement '{def.MetaRequirement}' not yet met.",
                        LogLevel.Info);
                    break;
                case UpgradePurchase.PurchaseResult.LoanUnpaid:
                    _monitor.Log($"Cannot purchase '{def.Id}': a loan is unpaid, and its original is bought with gold.", LogLevel.Info);
                    break;
                case UpgradePurchase.PurchaseResult.NoAnimalRoom:
                {
                    string family = AnimalCapacityRule.FamilyOf(def.Id);
                    _monitor.Log(
                        $"Cannot purchase '{def.Id}': the kept {family} buildings hold " +
                        $"{AnimalCapacityRule.Capacity(_store.State, family)} animals and " +
                        $"{AnimalCapacityRule.DemandFor(_store.State, def.Id)} already count against that room.",
                        LogLevel.Info);
                    break;
                }
            }
        }
    }
}
