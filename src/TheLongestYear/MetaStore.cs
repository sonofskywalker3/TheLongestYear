using StardewModdingAPI;
using TheLongestYear.Core;
using TheLongestYear.Loop;

namespace TheLongestYear
{
    /// <summary>
    /// Loads and persists both banked meta-state and the active run-state as per-save data, scoped to
    /// one playthrough and committed as part of the game's own save (never eagerly) — so neither can be
    /// save-scummed.
    /// </summary>
    internal sealed class MetaStore
    {
        private const string MetaDataKey = "meta-state";
        private const string RunDataKey = "run-state";
        private readonly IDataHelper _data;
        private JunimoStashService _stashService;

        public MetaState State { get; private set; } = new MetaState();
        public RunState Run { get; private set; } = new RunState();

        /// <summary>The loop the rewind is ending, snapshotted once for the recap page and the
        /// shop's suggested rows. Not saved: set by the rewind chain, cleared by the reset and on load.</summary>
        public LoopSummary OutgoingLoop { get; set; }

        /// <summary>True when the last <see cref="Load"/> read real on-disk TLY data rather than
        /// coalescing to fresh defaults. Lets ModEntry back-fill the run marker on pre-existing TLY
        /// saves (created before <see cref="MetaState.IsLongestYearRun"/> existed) without falsely
        /// claiming a brand-new non-TLY save as a run.</summary>
        public bool LoadedExistingData { get; private set; }

        public MetaStore(IDataHelper data) => _data = data;

        /// <summary>Connect the stash service so BankToMeta fires before each save.</summary>
        public void AttachStashService(JunimoStashService service)
            => _stashService = service;

        /// <summary>Load this playthrough's banked progress and active run. Call when a save is loaded.</summary>
        public void Load()
        {
            MetaState meta = _data.ReadSaveData<MetaState>(MetaDataKey);
            LoadedExistingData = meta != null;
            State = meta ?? new MetaState();
            OutgoingLoop = null;
            RunState run = _data.ReadSaveData<RunState>(RunDataKey);
            if (run == null)
            {
                // A run starting now: its JP ledger covers the whole loop. A saved run without a
                // ledger is from before it and starts one marked "since the update" on its first credit.
                run = new RunState();
                run.StartJpLedger();
            }
            Run = run;
        }

        /// <summary>Take the place of what was just loaded: a Year 2 farm brought back from its copy goes on
        /// with what the loops keep. Call right after <see cref="Load"/>, before anything reads either.</summary>
        public void Adopt(MetaState meta, RunState run)
        {
            State = meta;
            Run = run;
        }

        /// <summary>Put the run marker into a brand-new save before the game writes it for the first
        /// time. Call from SaveCreating: the game saves a new farm at character creation and SMAPI does
        /// not raise Saving for that write, so without this a farm quit before its first night loaded
        /// as a vanilla save (Nexus, 2026-09-14). Writes a fresh MetaState, never <see cref="State"/>,
        /// which may still hold the previous save's data at that moment. The marker also carries the
        /// new-game choices (<see cref="NewRunStamp.Marker"/>): before 0.19.47 they lived only in
        /// memory until the first night, so a farm quit before it reloaded on a TLY Custom board
        /// with mod items on, whatever the player picked.</summary>
        public void StampNewRunMarker(MetaState marker)
            => _data.WriteSaveData(MetaDataKey, marker);

        /// <summary>Commit banked progress and run-state into the save. Call from the game's Saving event.</summary>
        public void Save()
        {
            // Capture chest contents into MetaState before serialising.
            _stashService?.BankToMeta();
            _data.WriteSaveData(MetaDataKey, State);
            _data.WriteSaveData(RunDataKey, Run);
        }

        /// <summary>
        /// Reset <see cref="State"/> to a fresh <see cref="MetaState"/> and persist immediately
        /// (so a save reload picks up the wipe). Used by the <c>tly_wipemeta</c> debug command
        /// — lets the user test a true clean-slate run without deleting the underlying save file.
        /// <para>
        /// Side effect: external consumers that captured a direct reference to the old
        /// <see cref="State"/> instance (JunimoStashCapPatch, etc.) hold stale pointers after
        /// this call. The caller is expected to log a "reload the save" instruction so the
        /// user gets fresh service wiring.
        /// </para>
        /// </summary>
        public void WipeMeta()
        {
            State = new MetaState();
            Save();
        }
    }
}
