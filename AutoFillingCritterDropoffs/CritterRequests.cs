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
            internal Storage Storage;
            internal CavityInfo Room;
            internal HashSet<Tag> Tags;
            internal PrioritySetting Priority;
            internal byte World;
            internal int Remaining;
            internal List<int> CandidateIndices;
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
            internal int AvailableDestinationCount;
            internal List<Destination> CompatibleDestinations;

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
                AvailableDestinationCount = 0;
                CompatibleDestinations = null;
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
        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly List<List<int>> destinationCandidateLists = new List<List<int>>();
        private readonly HashSet<KPrefabID> accountedFor = new HashSet<KPrefabID>();
        private readonly HashSet<Capturable> ownedCaptures = new HashSet<Capturable>();
        private readonly HashSet<Capturable> selectedCaptures = new HashSet<Capturable>();
        private readonly HashSet<FetchAreaChore> countedAreas = new HashSet<FetchAreaChore>();
        private readonly List<Pickupable> areaPickups = new List<Pickupable>();
        private readonly Dictionary<(int World, Tag Tag), List<Destination>> destinationsByWorldAndTag =
            new Dictionary<(int, Tag), List<Destination>>();
        private readonly Dictionary<CavityInfo, List<Destination>> destinationsByRoom =
            new Dictionary<CavityInfo, List<Destination>>();
        private readonly Dictionary<CavityInfo, HashSet<Tag>> protectedTagsByRoom =
            new Dictionary<CavityInfo, HashSet<Tag>>();
        private readonly Dictionary<Storage, Destination> destinationsByStorage =
            new Dictionary<Storage, Destination>();
        private readonly Stack<List<Destination>> destinationListPool = new Stack<List<Destination>>();
        private readonly Stack<HashSet<Tag>> protectedTagPool = new Stack<HashSet<Tag>>();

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

            candidates.Clear();
            RefreshDestinations();
            accountedFor.Clear();
            ownedCaptures.Clear();
            selectedCaptures.Clear();
            countedAreas.Clear();
            for (int i = automaticCaptures.Count - 1; i >= 0; i--)
            {
                Capturable capturable = automaticCaptures[i].Get();
                if (capturable != null && capturable.IsMarkedForCapture)
                    ownedCaptures.Add(capturable);
                else
                    automaticCaptures.RemoveAt(i);
            }

            CountDeliveries();
            if (destinations.Exists(destination => destination.Remaining > 0))
                SelectCaptures();

            for (int i = automaticCaptures.Count - 1; i >= 0; i--)
            {
                Capturable capturable = automaticCaptures[i].Get();
                if (capturable != null && selectedCaptures.Contains(capturable))
                    continue;
                if (capturable != null && capturable.IsMarkedForCapture)
                    capturable.MarkForCapture(false);
                automaticCaptures.RemoveAt(i);
            }
        }

        // Scans every critter in the world, so it only runs when a drop-off still has room.
        private void SelectCaptures()
        {
            while (destinationCandidateLists.Count < destinations.Count)
                destinationCandidateLists.Add(new List<int>());
            for (int i = 0; i < destinations.Count; i++)
            {
                List<int> candidateIndices = destinationCandidateLists[i];
                candidateIndices.Clear();
                destinations[i].CandidateIndices = candidateIndices;
            }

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
                Candidate candidate = IndexCandidate(new Candidate(prefab, null, false, true));
                if (!HasDestination(candidate))
                    continue;
                Pickupable pickup = capturable.GetComponent<Pickupable>();
                if (pickup != null && pickup.IsReachable())
                    AddCandidate(candidate);
            }
            foreach (Capturable capturable in Components.Capturables.Items)
            {
                if (capturable == null || !capturable.isSpawned || !CanRequest(capturable))
                    continue;
                bool manual = capturable.IsMarkedForCapture && !ownedCaptures.Contains(capturable);
                KPrefabID prefab = capturable.GetComponent<KPrefabID>();
                Candidate candidate = IndexCandidate(new Candidate(prefab, manual ? null : capturable, true,
                    capturable.IsMarkedForCapture));
                if ((!manual && IsProtected(candidate)) || !HasDestination(candidate) ||
                    !MinionGroupProber.Get().IsReachable(capturable))
                    continue;
                AddCandidate(candidate);
            }

            foreach (Destination destination in destinations)
            {
                while (destination.Remaining > 0)
                {
                    Candidate best = default;
                    bool found = false;
                    int bestAlternatives = int.MaxValue;
                    foreach (int candidateIndex in destination.CandidateIndices)
                    {
                        Candidate candidate = candidates[candidateIndex];
                        if (accountedFor.Contains(candidate.Prefab))
                            continue;
                        int alternatives = candidate.AvailableDestinationCount - 1;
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
                        selectedCaptures.Add(best.Capture);
                        best.Capture.MarkForCapture(true, destination.Priority, updateMarkedPriority: true);
                        if (best.Capture.IsMarkedForCapture && !ownedCaptures.Contains(best.Capture))
                            automaticCaptures.Add(new Ref<Capturable>(best.Capture));
                    }
                }
            }
        }

        private void RefreshDestinations()
        {
            ClearDestinationIndexes();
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
                Storage storage = point.GetComponent<Storage>();
                var destination = new Destination
                {
                    Point = point,
                    Room = room,
                    Tags = point.GetComponent<TreeFilterable>().GetTags(),
                    Priority = point.GetComponent<Prioritizable>().GetMasterPriority(),
                    World = Grid.WorldIdx[cell],
                    Storage = storage,
                    Remaining = CreatureDeliveryPoint.States.ShouldBeOn(point.smi) &&
                        MinionGroupProber.Get().IsReachable(storage)
                        ? capacity.creatureLimit - capacity.storedCreatureCount : 0
                };
                destinations.Add(destination);
                destinationsByStorage[storage] = destination;
            }
            destinations.Sort((left, right) => right.Priority.CompareTo(left.Priority));
            IndexDestinations();
        }

        private void ClearDestinationIndexes()
        {
            foreach (List<Destination> matches in destinationsByWorldAndTag.Values)
            {
                matches.Clear();
                destinationListPool.Push(matches);
            }
            destinationsByWorldAndTag.Clear();
            foreach (List<Destination> roomDestinations in destinationsByRoom.Values)
            {
                roomDestinations.Clear();
                destinationListPool.Push(roomDestinations);
            }
            destinationsByRoom.Clear();
            foreach (HashSet<Tag> tags in protectedTagsByRoom.Values)
            {
                tags.Clear();
                protectedTagPool.Push(tags);
            }
            protectedTagsByRoom.Clear();
            destinationsByStorage.Clear();
        }

        private List<Destination> GetDestinationList()
        {
            return destinationListPool.Count == 0 ? new List<Destination>() : destinationListPool.Pop();
        }

        private HashSet<Tag> GetProtectedTagSet()
        {
            return protectedTagPool.Count == 0 ? new HashSet<Tag>() : protectedTagPool.Pop();
        }

        private void IndexDestinations()
        {
            foreach (Destination destination in destinations)
            {
                if (!destinationsByRoom.TryGetValue(destination.Room, out List<Destination> roomDestinations))
                {
                    roomDestinations = GetDestinationList();
                    destinationsByRoom.Add(destination.Room, roomDestinations);
                }
                roomDestinations.Add(destination);

                if (!protectedTagsByRoom.TryGetValue(destination.Room, out HashSet<Tag> protectedTags))
                {
                    protectedTags = GetProtectedTagSet();
                    protectedTagsByRoom.Add(destination.Room, protectedTags);
                }
                protectedTags.UnionWith(destination.Tags);

                foreach (Tag tag in destination.Tags)
                {
                    var key = (World: (int)destination.World, Tag: tag);
                    if (!destinationsByWorldAndTag.TryGetValue(key, out List<Destination> matches))
                    {
                        matches = GetDestinationList();
                        destinationsByWorldAndTag.Add(key, matches);
                    }
                    matches.Add(destination);
                }
            }
        }

        private Candidate IndexCandidate(Candidate candidate)
        {
            destinationsByWorldAndTag.TryGetValue((candidate.World, candidate.Tag),
                out candidate.CompatibleDestinations);
            if (candidate.CompatibleDestinations != null)
            {
                foreach (Destination destination in candidate.CompatibleDestinations)
                {
                    if (destination.Remaining > 0 &&
                        (!candidate.ExcludeSourceRoom || destination.Room != candidate.Room))
                        candidate.AvailableDestinationCount++;
                }
            }
            return candidate;
        }

        private void AddCandidate(Candidate candidate)
        {
            int candidateIndex = candidates.Count;
            candidates.Add(candidate);
            foreach (Destination destination in candidate.CompatibleDestinations)
            {
                if (destination.Remaining > 0 &&
                    (!candidate.ExcludeSourceRoom || destination.Room != candidate.Room))
                    destination.CandidateIndices.Add(candidateIndex);
            }
        }

        private void CountDeliveries()
        {
            foreach (Destination destination in destinations)
            {
                foreach (UnityEngine.GameObject item in destination.Storage.items)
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
                        if (area != null && countedAreas.Add(area))
                            CountAreaDeliveries(area, chore.fetcher);
                        else if (area == null && chore.fetchTarget != null)
                            CountDelivery(destination, chore.fetchTarget.KPrefabID);
                    }
                }
            }
        }

        private void CountAreaDeliveries(FetchAreaChore area, UnityEngine.GameObject fetcher)
        {
            areaPickups.Clear();
            Storage storage = fetcher.GetComponent<Storage>();
            if (storage != null)
            {
                foreach (UnityEngine.GameObject item in storage.items)
                {
                    Pickupable pickup = item != null ? item.GetComponent<Pickupable>() : null;
                    if (pickup != null)
                        areaPickups.Add(pickup);
                }
            }
            foreach (FetchAreaChore.StatesInstance.Reservation reservation in FetchReservations(area.smi))
            {
                if (reservation.pickupable != null)
                    areaPickups.Add(reservation.pickupable);
            }

            foreach (FetchAreaChore.StatesInstance.Delivery delivery in area.smi.deliveries)
            {
                FetchChore chore = delivery.chore;
                if (chore == null)
                    continue;
                foreach (Pickupable pickup in areaPickups)
                {
                    KPrefabID prefab = pickup.KPrefabID;
                    if (prefab == null || accountedFor.Contains(prefab) ||
                        !prefab.HasTag(GameTags.Creatures.Deliverable) || prefab.HasTag(GameTags.Dead) ||
                        prefab.HasTag(GameTags.MarkedForMove) ||
                        (chore.criteria == FetchChore.MatchCriteria.MatchID
                            ? !chore.tags.Contains(prefab.PrefabTag) : !prefab.HasTag(chore.tagsFirst)))
                        continue;
                    if (delivery.destination != null &&
                        destinationsByStorage.TryGetValue(delivery.destination, out Destination destination))
                        CountDelivery(destination, prefab);
                    else
                        accountedFor.Add(prefab);
                    break;
                }
            }
            areaPickups.Clear();
        }

        private void CountDelivery(Destination destination, KPrefabID prefab)
        {
            if (prefab != null && accountedFor.Add(prefab))
                ReserveRoom(destination, prefab.PrefabTag);
        }

        private bool HasDestination(Candidate candidate)
        {
            return candidate.AvailableDestinationCount > 0;
        }

        private void ReserveRoom(Destination destination, Tag tag)
        {
            // Drop-offs in the same room share arrivals, including overlapping filters.
            if (!destinationsByRoom.TryGetValue(destination.Room, out List<Destination> roomDestinations))
                return;
            foreach (Destination other in roomDestinations)
            {
                if (other.Room == destination.Room &&
                    (!other.Point.critterCapacity.filteredCount || other.Tags.Contains(tag)))
                {
                    bool wasAvailable = other.Remaining > 0;
                    other.Remaining--;
                    if (wasAvailable && other.Remaining <= 0)
                        RemoveDestinationFromCandidateCounts(other);
                }
            }
        }

        private void RemoveDestinationFromCandidateCounts(Destination destination)
        {
            if (destination.CandidateIndices == null)
                return;
            // Availability only decreases during selection, so each linked candidate loses this option once.
            foreach (int candidateIndex in destination.CandidateIndices)
            {
                Candidate candidate = candidates[candidateIndex];
                candidate.AvailableDestinationCount--;
                candidates[candidateIndex] = candidate;
            }
        }

        private bool IsProtected(Candidate candidate)
        {
            return candidate.Room != null &&
                protectedTagsByRoom.TryGetValue(candidate.Room, out HashSet<Tag> tags) &&
                tags.Contains(candidate.Tag);
        }

        private static bool CanRequest(Capturable capturable)
        {
            Movable movable = capturable.GetComponent<Movable>();
            return capturable.IsCapturable() && !capturable.HasTag(GameTags.Dead) &&
                (movable == null || !movable.IsMarkedForMove);
        }
    }
}
