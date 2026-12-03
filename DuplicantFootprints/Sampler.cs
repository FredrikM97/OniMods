using System.Collections.Generic;

namespace DuplicantFootprints
{
    public sealed class Sampler : KMonoBehaviour, ISim1000ms
    {
        private static readonly Dictionary<int, Sampler> live = new Dictionary<int, Sampler>();
        private Navigator navigator;
        private KPrefabID prefabId;
        private int duplicantId = -1;
        private int lastPathCell;

        internal static IReadOnlyDictionary<int, Sampler> Live => live;
        internal static int RosterRevision { get; private set; }
        internal MinionIdentity Identity { get; private set; }
        internal bool IsAlive => prefabId != null && !prefabId.HasTag(GameTags.Dead);

        protected override void OnSpawn()
        {
            base.OnSpawn();
            navigator = GetComponent<Navigator>();
            prefabId = GetComponent<KPrefabID>();
            duplicantId = prefabId.InstanceID;
            Identity = GetComponent<MinionIdentity>();
            lastPathCell = Grid.PosToCell(this);
            live[duplicantId] = this;
            RosterRevision++;
        }

        protected override void OnCleanUp()
        {
            if (live.TryGetValue(duplicantId, out Sampler registered) &&
                ReferenceEquals(registered, this))
            {
                live.Remove(duplicantId);
                RosterRevision++;
            }
            base.OnCleanUp();
        }

        internal static void Reset()
        {
            live.Clear();
            RosterRevision++;
        }

        public void Sim1000ms(float dt)
        {
            if (!CanRecord() || dt <= 0f)
                return;

            int cell = Grid.PosToCell(this);
            if (Grid.IsValidCell(cell))
                FootprintsHistory.Instance.Record(duplicantId, cell, dt,
                    navigator != null && navigator.IsMoving(), false);
        }

        internal void ReachedPathCell()
        {
            if (!CanRecord())
                return;

            int cell = Grid.PosToCell(this);
            if (!Grid.IsValidCell(cell) || cell == lastPathCell)
                return;
            lastPathCell = cell;
            FootprintsHistory.Instance.Record(duplicantId, cell, 0f, false, true);
        }

        private bool CanRecord()
        {
            return FootprintsHistory.Instance != null && GameClock.Instance != null &&
                IsAlive;
        }
    }
}
