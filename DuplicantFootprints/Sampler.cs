using System.Collections.Generic;
using UnityEngine;

namespace DuplicantFootprints
{
    public sealed class Sampler : KMonoBehaviour, ISim1000ms
    {
        private static readonly Dictionary<int, Sampler> live = new Dictionary<int, Sampler>();
        // Every moving critter advances paths, so avoid GetComponent on each step.
        private static readonly Dictionary<Navigator, Sampler> byNavigator = new Dictionary<Navigator, Sampler>();
        private Navigator navigator;
        private KPrefabID prefabId;
        private int duplicantId = -1;
        private int lastPathCell;
        private bool dead;

        internal static IReadOnlyDictionary<int, Sampler> Live => live;
        internal static int RosterRevision { get; private set; }
        internal MinionIdentity Identity { get; private set; }
        internal bool IsAlive => !dead && prefabId != null && !prefabId.HasTag(GameTags.Dead);

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenu);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            navigator = GetComponent<Navigator>();
            prefabId = GetComponent<KPrefabID>();
            duplicantId = prefabId.InstanceID;
            Identity = GetComponent<MinionIdentity>();
            lastPathCell = Grid.PosToCell(this);
            Subscribe((int)GameHashes.Died, OnDied);
            if (!IsAlive)
            {
                OnDied(null);
                return;
            }
            live[duplicantId] = this;
            if (navigator != null)
                byNavigator[navigator] = this;
            RosterRevision++;
        }

        internal static void ReachedPathCell(Navigator navigator)
        {
            if (byNavigator.Count != 0 && byNavigator.TryGetValue(navigator, out Sampler sampler))
                sampler.ReachedPathCell();
        }

        private void OnRefreshUserMenu(object data)
        {
            Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
                iconName: "action_navigable_regions",
                text: "View footprints",
                on_click: Inspect,
                tooltipText: "Open Duplicant Footprints and pin this Duplicant. Does not move the camera."));
        }

        private void Inspect()
        {
            if (Identity == null || Overlay.Instance == null)
            {
                Debug.LogWarning("[DuplicantFootprints] Cannot inspect footprints: Duplicant or overlay is unavailable.");
                return;
            }
            Overlay.Instance.Inspect(Identity);
        }

        private void OnDied(object data)
        {
            dead = true;
            if (live.TryGetValue(duplicantId, out Sampler registered))
            {
                if (!ReferenceEquals(registered, this))
                    return;
                live.Remove(duplicantId);
                RosterRevision++;
            }
            FootprintsHistory.Instance?.Store.RemoveDuplicant(duplicantId);
        }

        protected override void OnCleanUp()
        {
            if (navigator != null && byNavigator.TryGetValue(navigator, out Sampler byPath) &&
                ReferenceEquals(byPath, this))
                byNavigator.Remove(navigator);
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
            byNavigator.Clear();
            RosterRevision++;
        }

        public void Sim1000ms(float dt)
        {
            if (dead || (prefabId != null && prefabId.HasTag(GameTags.Dead)))
            {
                OnDied(null);
                return;
            }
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
