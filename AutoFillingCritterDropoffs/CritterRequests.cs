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
            internal byte World;
            internal int Remaining;
        }

        private struct Candidate
        {
            internal KPrefabID Prefab;
            internal Capturable Capture;
            internal bool ExcludeSourceRoom;
            internal bool Existing;
            internal int World;
            internal CavityInfo Room;
            internal Tag Tag;

            internal Candidate(KPrefabID prefab, Capturable capture, bool excludeSourceRoom, bool existing)
            {
                Prefab = prefab;
                Capture = capture;
                ExcludeSourceRoom = excludeSourceRoom;
                Existing = existing;
                int cell = Grid.PosToCell(prefab);
                World = Grid.IsValidCell(cell) ? Grid.WorldIdx[cell] : -1;
                Room = World >= 0 && excludeSourceRoom
                    ? Game.Instance.roomProber.GetCavityForCell(cell) : null;
                Tag = prefab.PrefabTag;
            }
        }

        private static readonly AccessTools.FieldRef<CreatureDeliveryPoint, List<FetchOrder2>> Fetches =
            AccessTools.FieldRefAccess<CreatureDeliveryPoint, List<FetchOrder2>>("fetches");

        private static readonly AccessTools.FieldRef<FetchAreaChore.StatesInstance, List<FetchAreaChore.StatesInstance.Reservation>>
            FetchReservations = AccessTools.FieldRefAccess<FetchAreaChore.StatesInstance,
                List<FetchAreaChore.StatesInstance.Reservation>>("reservations");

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
            for (int i = automaticCaptures.Count - 1; i >= 0; i--)
            {
                Capturable capturable = automaticCaptures[i].Get();
                if (capturable != null && capturable.IsMarkedForCapture)
                    ownedCaptures.Add(capturable);
                else
                    automaticCaptures.RemoveAt(i);
            }

            CountDeliveries();
            var selected = new HashSet<Capturable>();
            if (destinations.Exists(destination => destination.Remaining > 0))
                SelectCaptures(selected);

            for (int i = automaticCaptures.Count - 1; i >= 0; i--)
            {
                Capturable capturable = automaticCaptures[i].Get();
                if (capturable != null && selected.Contains(capturable))
                    continue;
                if (capturable != null && capturable.IsMarkedForCapture)
                    capturable.MarkForCapture(false);
                automaticCaptures.RemoveAt(i);
            }
        }

        // Scans every critter in the world, so it only runs when a drop-off still has room.
        private void SelectCaptures(HashSet<Capturable> selected)
        {
            var candidates = new List<Candidate>();
            // Every bagged or trapped critter is also Capturable, so this skips all other items in the world.
            foreach (Capturable capturable in Components.Capturables.Items)
            {
                if (capturable == null || !capturable.isSpawned)
                    continue;
                KPrefabID prefab = capturable.GetComponent<KPrefabID>();
                if (prefab == null || !prefab.HasTag(GameTags.Creatures.Deliverable) ||
                    prefab.HasTag(GameTags.Dead) || prefab.HasTag(GameTags.MarkedForMove) ||
                    accountedFor.Contains(prefab))
                    continue;
                var candidate = new Candidate(prefab, null, false, true);
                if (!HasDestination(candidate))
                    continue;
                Pickupable pickup = capturable.GetComponent<Pickupable>();
                if (pickup != null && pickup.IsReachable())
                    candidates.Add(candidate);
            }
            foreach (Capturable capturable in Components.Capturables.Items)
            {
                if (capturable == null || !capturable.isSpawned || !CanRequest(capturable))
                    continue;
                bool manual = capturable.IsMarkedForCapture && !ownedCaptures.Contains(capturable);
                KPrefabID prefab = capturable.GetComponent<KPrefabID>();
                var candidate = new Candidate(prefab, manual ? null : capturable, true,
                    capturable.IsMarkedForCapture);
                if ((!manual && IsProtected(candidate)) || !HasDestination(candidate) ||
                    !MinionGroupProber.Get().IsReachable(capturable))
                    continue;
                candidates.Add(candidate);
            }

            foreach (Destination destination in destinations)
            {
                while (destination.Remaining > 0)
                {
                    Candidate best = default;
                    bool found = false;
                    int bestAlternatives = int.MaxValue;
                    foreach (Candidate candidate in candidates)
                    {
                        if (accountedFor.Contains(candidate.Prefab) ||
                            !CanDeliverTo(destination, candidate))
                            continue;
                        int alternatives = 0;
                        foreach (Destination other in destinations)
                        {
                            if (other != destination && other.Remaining > 0 &&
                                CanDeliverTo(other, candidate))
                            {
                                alternatives++;
                                if (alternatives > bestAlternatives)
                                    break;
                            }
                        }
                        if (alternatives < bestAlternatives ||
                            (alternatives == bestAlternatives && candidate.Existing &&
                                (!found || !best.Existing)))
                        {
                            best = candidate;
                            found = true;
                            bestAlternatives = alternatives;
                        }
                        // Zero alternatives and an existing order is the best possible match.
                        if (bestAlternatives == 0 && best.Existing)
                            break;
                    }
                    if (!found)
                        break;
                    accountedFor.Add(best.Prefab);
                    ReserveRoom(destination, best.Prefab.PrefabTag);
                    if (best.Capture != null)
                    {
                        selected.Add(best.Capture);
                        best.Capture.MarkForCapture(true, destination.Priority, updateMarkedPriority: true);
                        if (best.Capture.IsMarkedForCapture && !ownedCaptures.Contains(best.Capture))
                            automaticCaptures.Add(new Ref<Capturable>(best.Capture));
                    }
                }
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
                    World = Grid.WorldIdx[cell],
                    Remaining = CreatureDeliveryPoint.States.ShouldBeOn(point.smi) &&
                        MinionGroupProber.Get().IsReachable(point.GetComponent<Storage>())
                        ? capacity.creatureLimit - capacity.storedCreatureCount : 0
                });
            }
            destinations.Sort((left, right) => right.Priority.CompareTo(left.Priority));
        }

        private void CountDeliveries()
        {
            var areas = new HashSet<FetchAreaChore>();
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
                        if (!chore.InProgress())
                            continue;
                        ChoreDriver driver = chore.fetcher != null
                            ? chore.fetcher.GetComponent<ChoreDriver>() : null;
                        FetchAreaChore area = driver != null ? driver.GetCurrentChore() as FetchAreaChore : null;
                        if (area != null && areas.Add(area))
                            CountAreaDeliveries(area, chore.fetcher);
                        else if (area == null && chore.fetchTarget != null)
                            CountDelivery(destination, chore.fetchTarget.KPrefabID);
                    }
                }
            }
        }

        private void CountAreaDeliveries(FetchAreaChore area, UnityEngine.GameObject fetcher)
        {
            var pickups = new List<Pickupable>();
            Storage storage = fetcher.GetComponent<Storage>();
            if (storage != null)
            {
                foreach (UnityEngine.GameObject item in storage.items)
                {
                    Pickupable pickup = item != null ? item.GetComponent<Pickupable>() : null;
                    if (pickup != null)
                        pickups.Add(pickup);
                }
            }
            foreach (FetchAreaChore.StatesInstance.Reservation reservation in FetchReservations(area.smi))
            {
                if (reservation.pickupable != null)
                    pickups.Add(reservation.pickupable);
            }

            foreach (FetchAreaChore.StatesInstance.Delivery delivery in area.smi.deliveries)
            {
                FetchChore chore = delivery.chore;
                if (chore == null)
                    continue;
                foreach (Pickupable pickup in pickups)
                {
                    KPrefabID prefab = pickup.KPrefabID;
                    if (prefab == null || accountedFor.Contains(prefab) ||
                        !prefab.HasTag(GameTags.Creatures.Deliverable) || prefab.HasTag(GameTags.Dead) ||
                        prefab.HasTag(GameTags.MarkedForMove) ||
                        (chore.criteria == FetchChore.MatchCriteria.MatchID
                            ? !chore.tags.Contains(prefab.PrefabTag) : !prefab.HasTag(chore.tagsFirst)))
                        continue;
                    Destination destination = destinations.Find(item =>
                        item.Point.GetComponent<Storage>() == delivery.destination);
                    if (destination != null)
                        CountDelivery(destination, prefab);
                    else
                        accountedFor.Add(prefab);
                    break;
                }
            }
        }

        private void CountDelivery(Destination destination, KPrefabID prefab)
        {
            if (prefab != null && accountedFor.Add(prefab))
                ReserveRoom(destination, prefab.PrefabTag);
        }

        private bool HasDestination(Candidate candidate)
        {
            foreach (Destination destination in destinations)
                if (destination.Remaining > 0 && CanDeliverTo(destination, candidate))
                    return true;
            return false;
        }

        private static bool CanDeliverTo(Destination destination, Candidate candidate)
        {
            return candidate.World == destination.World && destination.Tags.Contains(candidate.Tag) &&
                (!candidate.ExcludeSourceRoom || destination.Room != candidate.Room);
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

        private bool IsProtected(Candidate candidate)
        {
            foreach (Destination destination in destinations)
            {
                if (destination.Room == candidate.Room && destination.Tags.Contains(candidate.Tag))
                    return true;
            }
            return false;
        }

        private static bool CanRequest(Capturable capturable)
        {
            Movable movable = capturable.GetComponent<Movable>();
            return capturable.IsCapturable() && !capturable.HasTag(GameTags.Dead) &&
                (movable == null || !movable.IsMarkedForMove);
        }
    }
}
