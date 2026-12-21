using System.Collections.Generic;
using KSerialization;

namespace DuplicantFootprints
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class FootprintsHistory : KMonoBehaviour, ISaveLoadable, ISim1000ms
    {
        [Serialize]
        private Dictionary<int, DuplicantFootprintHistory> duplicants = new Dictionary<int, DuplicantFootprintHistory>();

        private HistoryStore store;

        internal static FootprintsHistory Instance { get; private set; }
        internal HistoryStore Store => store ?? (store = new HistoryStore(duplicants, GetWorld));

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Instance = this;
            Prune();
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
                Reset();
            base.OnCleanUp();
        }

        internal static void Reset()
        {
            Instance = null;
            Overlay.Reset();
        }

        internal void InvalidateWorlds()
        {
            store?.InvalidateWorlds();
        }

        public void Sim1000ms(float dt)
        {
            Prune();
        }

        internal void Record(int duplicantId, int cell, float seconds, bool moving, bool crossing)
        {
            Store.Record(duplicantId, cell, GameClock.Instance.GetCycle(), FootprintsOptions.Cycles,
                seconds, moving, crossing);
        }

        internal void Prune()
        {
            if (GameClock.Instance != null)
                Store.Prune(GameClock.Instance.GetCycle(), FootprintsOptions.Cycles);
        }

        internal Snapshot GetSnapshot(int? duplicantId, int worldId)
        {
            Prune();
            return Store.GetSnapshot(duplicantId, worldId);
        }

        private static int GetWorld(int cell)
        {
            return Grid.IsValidCell(cell) ? Grid.WorldIdx[cell] : -1;
        }
    }
}
