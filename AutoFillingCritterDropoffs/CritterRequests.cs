using System.Collections.Generic;
using HarmonyLib;
using KSerialization;

namespace AutoFillingCritterDropoffs
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class CritterRequests : KMonoBehaviour, ISim1000ms, ISaveLoadable
    {
        private sealed class Destination
        {
            internal CreatureDeliveryPoint Point;
            internal CavityInfo Room;
            internal HashSet<Tag> Tags;
            internal PrioritySetting Priority;
            internal int Cell;
            internal int Remaining;
        }

        private static readonly AccessTools.FieldRef<CreatureDeliveryPoint, List<FetchOrder2>> Fetches =
            AccessTools.FieldRefAccess<CreatureDeliveryPoint, List<FetchOrder2>>("fetches");

        [Serialize]
        private List<Ref<Capturable>> automaticCaptures = new List<Ref<Capturable>>();

        private readonly List<CreatureDeliveryPoint> dropOffs = new List<CreatureDeliveryPoint>();
        private readonly List<Destination> destinations = new List<Destination>();
        private readonly HashSet<KPrefabID> accountedFor = new HashSet<KPrefabID>();
        private readonly HashSet<Capturable> ownedCaptures = new HashSet<Capturable>();

        internal static CritterRequests Instance { get; private set; }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
                Instance = null;
            base.OnCleanUp();
        }

        internal void Register(CreatureDeliveryPoint point)
        {
            dropOffs.Add(point);
        }

        internal void Unregister(CreatureDeliveryPoint point)
        {
            dropOffs.Remove(point);
        }

        public void Sim1000ms(float dt)
        {
            if (Game.Instance == null || Game.Instance.roomProber == null || MinionGroupProber.Get() == null)
                return;

            RefreshDestinations();
            accountedFor.Clear();
            ownedCaptures.Clear();
            foreach (Ref<Capturable> reference in automaticCaptures)
            {
                Capturable capturable = reference.Get();
                if (capturable != null && capturable.IsMarkedForCapture)
                    ownedCaptures.Add(capturable);
            }

            CountDeliveries();
            foreach (Pickupable pickup in Components.Pickupables.Items)
            {
                if (pickup != null && pickup.isSpawned && pickup.HasTag(GameTags.Creatures.Deliverable) &&
                    !pickup.HasTag(GameTags.Dead) && !pickup.HasTag(GameTags.MarkedForMove) &&
                    !accountedFor.Contains(pickup.KPrefabID) && pickup.IsReachable())
                    ReserveAvailable(pickup.KPrefabID, excludeSourceRoom: false);
            }
            foreach (Capturable capturable in Components.Capturables.Items)
            {
                if (capturable != null && capturable.isSpawned && capturable.IsMarkedForCapture &&
                    !ownedCaptures.Contains(capturable) && CanRequest(capturable))
                    ReserveAvailable(capturable.GetComponent<KPrefabID>());
            }

            for (int i = automaticCaptures.Count - 1; i >= 0; i--)
            {
                Capturable capturable = automaticCaptures[i].Get();
                Destination destination = capturable != null && capturable.IsMarkedForCapture &&
                    CanRequest(capturable) && !IsProtected(capturable.GetComponent<KPrefabID>())
                    ? ReserveAvailable(capturable.GetComponent<KPrefabID>()) : null;
                if (destination == null)
                {
                    if (capturable != null && capturable.IsMarkedForCapture)
                        capturable.MarkForCapture(false);
                    automaticCaptures.RemoveAt(i);
                }
                else
                    capturable.MarkForCapture(true, destination.Priority, updateMarkedPriority: true);
            }

            foreach (Capturable capturable in Components.Capturables.Items)
            {
                if (capturable == null || !capturable.isSpawned || capturable.IsMarkedForCapture ||
                    !CanRequest(capturable))
                    continue;
                KPrefabID prefab = capturable.GetComponent<KPrefabID>();
                if (IsProtected(prefab))
                    continue;
                Destination destination = ReserveAvailable(prefab);
                if (destination == null)
                    continue;
                capturable.MarkForCapture(true, destination.Priority);
                if (capturable.IsMarkedForCapture)
                    automaticCaptures.Add(new Ref<Capturable>(capturable));
            }
        }

        private void RefreshDestinations()
        {
            destinations.Clear();
            foreach (CreatureDeliveryPoint point in dropOffs)
            {
                if (point == null || !point.isSpawned)
                    continue;
                BaggableCritterCapacityTracker capacity = point.critterCapacity;
                int cell = Grid.OffsetCell(Grid.PosToCell(point), capacity.cavityOffset);
                if (!Grid.IsValidCell(cell))
                    continue;
                CavityInfo room = Game.Instance.roomProber.GetCavityForCell(cell);
                if (room == null)
                    continue;
                capacity.RefreshCreatureCount();
                destinations.Add(new Destination
                {
                    Point = point,
                    Room = room,
                    Tags = point.GetComponent<TreeFilterable>().GetTags(),
                    Priority = point.GetComponent<Prioritizable>().GetMasterPriority(),
                    Cell = cell,
                    Remaining = CreatureDeliveryPoint.States.ShouldBeOn(point.smi) &&
                        MinionGroupProber.Get().IsReachable(point.GetComponent<Storage>())
                        ? capacity.creatureLimit - capacity.storedCreatureCount : 0
                });
            }
            destinations.Sort((left, right) => right.Priority.CompareTo(left.Priority));
        }

        private void CountDeliveries()
        {
            foreach (Destination destination in destinations)
            {
                foreach (UnityEngine.GameObject item in destination.Point.GetComponent<Storage>().items)
                {
                    if (item != null)
                        CountDelivery(destination, item.GetComponent<KPrefabID>());
                }
                foreach (FetchOrder2 order in Fetches(destination.Point))
                {
                    foreach (FetchChore chore in order.Chores)
                    {
                        if (chore.InProgress() && chore.fetchTarget != null)
                            CountDelivery(destination, chore.fetchTarget.KPrefabID);
                    }
                }
            }
        }

        private void CountDelivery(Destination destination, KPrefabID prefab)
        {
            if (prefab != null && accountedFor.Add(prefab))
                ReserveRoom(destination, prefab.PrefabTag);
        }

        private Destination ReserveAvailable(KPrefabID prefab, bool excludeSourceRoom = true)
        {
            if (accountedFor.Contains(prefab))
                return null;
            int cell = Grid.PosToCell(prefab);
            if (!Grid.IsValidCell(cell))
                return null;
            CavityInfo source = Game.Instance.roomProber.GetCavityForCell(cell);
            foreach (Destination destination in destinations)
            {
                if (destination.Remaining > 0 && (!excludeSourceRoom || destination.Room != source) &&
                    Grid.WorldIdx[cell] == Grid.WorldIdx[destination.Cell] &&
                    destination.Tags.Contains(prefab.PrefabTag))
                {
                    accountedFor.Add(prefab);
                    ReserveRoom(destination, prefab.PrefabTag);
                    return destination;
                }
            }
            return null;
        }

        private void ReserveRoom(Destination destination, Tag tag)
        {
            // Drop-offs in the same room share arrivals, including overlapping filters.
            foreach (Destination other in destinations)
            {
                if (other.Room == destination.Room &&
                    (!other.Point.critterCapacity.filteredCount || other.Tags.Contains(tag)))
                    other.Remaining--;
            }
        }

        private bool IsProtected(KPrefabID prefab)
        {
            CavityInfo room = Game.Instance.roomProber.GetCavityForCell(Grid.PosToCell(prefab));
            foreach (Destination destination in destinations)
            {
                if (destination.Room == room && destination.Tags.Contains(prefab.PrefabTag))
                    return true;
            }
            return false;
        }

        private static bool CanRequest(Capturable capturable)
        {
            Movable movable = capturable.GetComponent<Movable>();
            return capturable.IsCapturable() && !capturable.HasTag(GameTags.Dead) &&
                (movable == null || !movable.IsMarkedForMove) &&
                MinionGroupProber.Get().IsReachable(capturable);
        }
    }
}
