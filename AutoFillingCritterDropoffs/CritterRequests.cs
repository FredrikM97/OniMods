using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSerialization;

namespace AutoFillingCritterDropoffs
{
    [SerializationConfig(MemberSerialization.OptIn)]
    // Drop-off demand changes slowly, so planning runs on the 4-second tick instead of every second.
    public sealed partial class CritterRequests : KMonoBehaviour, ISim4000ms, ISaveLoadable
    {
        // KPrefabID equality compares species, but delivery accounting tracks individual critters.
        private sealed class PrefabIdentity : IEqualityComparer<KPrefabID>
        {
            public bool Equals(KPrefabID left, KPrefabID right)
            {
                return ReferenceEquals(left, right);
            }

            public int GetHashCode(KPrefabID prefab)
            {
                return RuntimeHelpers.GetHashCode(prefab);
            }
        }

        private sealed class Destination
        {
            internal CreatureDeliveryPoint Point;
            internal Storage Storage;
            internal TreeFilterable Filter;
            internal Prioritizable Prioritizable;
            internal CavityInfo Room;
            internal HashSet<Tag> Tags;
            internal PrioritySetting Priority;
            internal byte World;
            internal int Remaining;
            internal List<int> CandidateIndices;
            internal bool Indexed;
        }

        private struct Candidate
        {
            internal KPrefabID Prefab;
            internal Capturable Capture;
            internal Prioritizable Prioritizable;
            internal bool ExcludeSourceRoom;
            internal bool Existing;
            internal CavityInfo Room;
            internal int AvailableDestinationCount;
            internal List<Destination> CompatibleDestinations;

            internal Candidate(CritterEntry entry, Capturable capture, bool excludeSourceRoom, bool existing,
                CavityInfo room)
            {
                Prefab = entry.Prefab;
                Capture = capture;
                Prioritizable = entry.Prioritizable;
                ExcludeSourceRoom = excludeSourceRoom;
                Existing = existing;
                Room = room;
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

        private readonly List<Destination> dropOffs = new List<Destination>();
        private readonly List<Destination> destinations = new List<Destination>();
        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly List<List<int>> destinationCandidateLists = new List<List<int>>();
        private readonly HashSet<KPrefabID> accountedFor = new HashSet<KPrefabID>(new PrefabIdentity());
        private readonly List<SpeciesBucket> requestedBuckets = new List<SpeciesBucket>();
        private readonly int[] demandByWorld = new int[256];
        // Failed searches and housed critters are remembered for one generation. A new cycle or a
        // drop-off change starts a new generation; a new critter clears its species' failed search.
        private int searchGeneration;
        private int searchCycle = -1;
        private readonly HashSet<Capturable> ownedCaptures = new HashSet<Capturable>();
        private readonly HashSet<Capturable> selectedCaptures = new HashSet<Capturable>();
        private readonly HashSet<FetchAreaChore> countedAreas = new HashSet<FetchAreaChore>();
        private readonly List<Pickupable> areaPickups = new List<Pickupable>();
        private readonly Dictionary<(int World, Tag Tag), List<Destination>> destinationsByWorldAndTag =
            new Dictionary<(int, Tag), List<Destination>>();
        private readonly Dictionary<CavityInfo, List<Destination>> destinationsByRoom =
            new Dictionary<CavityInfo, List<Destination>>();
        private bool destinationIndexesDirty = true;

        internal static CritterRequests Instance { get; private set; }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnCleanUp()
        {
            ReleaseRegistrations();
            if (Instance == this)
                Instance = null;
            base.OnCleanUp();
        }

        private void ReleaseRegistrations()
        {
            StopTrackingCritters();
            searchCycle = -1;
            foreach (Destination destination in dropOffs)
            {
                if (destination.Filter != null)
                    destination.Filter.OnFilterChanged -= OnFilterChanged;
            }
            dropOffs.Clear();
        }

        internal static void Reset()
        {
            if (Instance != null)
                Instance.ReleaseRegistrations();
            Instance = null;
        }

        internal void Register(CreatureDeliveryPoint point)
        {
            var destination = new Destination
            {
                Point = point,
                Storage = point.GetComponent<Storage>(),
                Filter = point.GetComponent<TreeFilterable>(),
                Prioritizable = point.GetComponent<Prioritizable>()
            };
            destination.Filter.OnFilterChanged += OnFilterChanged;
            dropOffs.Add(destination);
            destinationIndexesDirty = true;
            speciesFiltersDirty = true;
        }

        internal void Unregister(CreatureDeliveryPoint point)
        {
            for (int i = 0; i < dropOffs.Count; i++)
            {
                if (dropOffs[i].Point != point)
                    continue;
                if (dropOffs[i].Filter != null)
                    dropOffs[i].Filter.OnFilterChanged -= OnFilterChanged;
                dropOffs.RemoveAt(i);
                destinationIndexesDirty = true;
                speciesFiltersDirty = true;
                if (dropOffs.Count == 0)
                    StopTrackingCritters();
                break;
            }
        }

        private void OnFilterChanged(HashSet<Tag> tags)
        {
            destinationIndexesDirty = true;
            speciesFiltersDirty = true;
        }

        public void Sim4000ms(float dt)
        {
            if (Game.Instance == null || Game.Instance.roomProber == null || MinionGroupProber.Get() == null)
                return;
            if (dropOffs.Count > 0)
                RefreshCritterIndex();
            int cycle = GameClock.Instance != null ? GameClock.Instance.GetCycle() : -1;
            if (cycle != searchCycle)
            {
                searchCycle = cycle;
                searchGeneration++;
            }

            candidates.Clear();
            selectionHeap.Clear();
            heapPositions.Clear();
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

        // Only visits species accepted by a drop-off with room.
        private void SelectCaptures()
        {
            requestedBuckets.Clear();
            System.Array.Clear(demandByWorld, 0, demandByWorld.Length);
            foreach (Destination destination in destinations)
            {
                if (destination.Remaining <= 0)
                    continue;
                demandByWorld[destination.World] += destination.Remaining;
                foreach (Tag tag in destination.Tags)
                {
                    if (!capturablesBySpecies.TryGetValue(tag, out SpeciesBucket bucket))
                        continue;
                    if (bucket.Waiting.Count == 0)
                        requestedBuckets.Add(bucket);
                    bucket.Waiting.Add(destination);
                }
            }
            if (requestedBuckets.Count == 0)
                return;
            while (destinationCandidateLists.Count < destinations.Count)
                destinationCandidateLists.Add(new List<int>());
            for (int i = 0; i < destinations.Count; i++)
            {
                List<int> candidateIndices = destinationCandidateLists[i];
                candidateIndices.Clear();
                destinations[i].CandidateIndices = candidateIndices;
            }

            // Pass 1 reads only a flag and a tag per critter. It keeps bagged critters and current
            // capture orders (automatic or manual) in play, so later passes never replace them.
            foreach (SpeciesBucket bucket in requestedBuckets)
            {
                foreach (CritterEntry entry in bucket.Entries)
                {
                    if (!entry.Capture.isSpawned)
                        continue;
                    if (entry.Prefab.HasTag(GameTags.Creatures.Deliverable))
                        AddBaggedCandidate(entry);
                    if (entry.Capture.IsMarkedForCapture)
                        AddCaptureCandidate(entry);
                }
            }
            // Candidates can only serve drop-offs in their world. Each pick removes at most one
            // candidate from another drop-off, so the world's total demand is a safe upper bound.
            foreach (SpeciesBucket bucket in requestedBuckets)
            {
                if (bucket.ExhaustedGeneration == searchGeneration || HasEnoughCandidates(bucket.Waiting))
                    continue;
                bool enough = false;
                foreach (CritterEntry entry in bucket.Entries)
                {
                    if (!entry.Capture.isSpawned || entry.Capture.IsMarkedForCapture ||
                        entry.HousedGeneration == searchGeneration)
                        continue;
                    if (AddCaptureCandidate(entry) && HasEnoughCandidates(bucket.Waiting))
                    {
                        enough = true;
                        break;
                    }
                }
                if (!enough)
                    bucket.ExhaustedGeneration = searchGeneration;
            }
            foreach (SpeciesBucket bucket in requestedBuckets)
                bucket.Waiting.Clear();

            foreach (Destination destination in destinations)
            {
                if (destination.Remaining <= 0)
                    continue;
                BuildSelectionHeap(destination);
                while (destination.Remaining > 0 && selectionHeap.Count > 0)
                {
                    Candidate best = candidates[PopCandidate()];
                    accountedFor.Add(best.Prefab);
                    ReserveRoom(destination, best.Prefab.PrefabTag);
                    if (best.Capture != null)
                    {
                        selectedCaptures.Add(best.Capture);
                        Prioritizable priority = best.Prioritizable;
                        if (!best.Capture.IsMarkedForCapture || priority == null ||
                            priority.GetMasterPriority().CompareTo(destination.Priority) != 0)
                            best.Capture.MarkForCapture(true, destination.Priority, updateMarkedPriority: true);
                        if (best.Capture.IsMarkedForCapture && !ownedCaptures.Contains(best.Capture))
                            automaticCaptures.Add(new Ref<Capturable>(best.Capture));
                    }
                }
                ClearSelectionHeap();
            }
        }

        private void AddBaggedCandidate(CritterEntry entry)
        {
            KPrefabID prefab = entry.Prefab;
            if (prefab.HasTag(GameTags.Dead) || prefab.HasTag(GameTags.MarkedForMove) ||
                accountedFor.Contains(prefab))
                return;
            if (!TryGetOpenDestinations(entry, out _, out List<Destination> matches) || entry.Pickup == null)
                return;
            Candidate candidate = IndexCandidate(new Candidate(entry, null, false, true, null), matches);
            if (HasDestination(candidate) && entry.Pickup.IsReachable())
                AddCandidate(candidate);
        }

        private bool AddCaptureCandidate(CritterEntry entry)
        {
            Capturable capturable = entry.Capture;
            if (!TryGetOpenDestinations(entry, out int cell, out List<Destination> matches))
                return false;
            bool manual = capturable.IsMarkedForCapture && !ownedCaptures.Contains(capturable);
            CavityInfo room = Game.Instance.roomProber.GetCavityForCell(cell);
            // Housed critters are rejected with one array lookup and then skipped for the rest of
            // the generation, before candidate setup and IsCapturable's GetComponent calls.
            if (!manual && IsProtected(room, entry.Prefab.PrefabTag))
            {
                entry.HousedGeneration = searchGeneration;
                return false;
            }
            Candidate candidate = IndexCandidate(new Candidate(entry, manual ? null : capturable, true,
                capturable.IsMarkedForCapture, room), matches);
            if (!HasDestination(candidate) || !CanRequest(entry) || !MinionGroupProber.Get().IsReachable(capturable))
                return false;
            AddCandidate(candidate);
            return true;
        }

        private bool HasEnoughCandidates(List<Destination> waiting)
        {
            foreach (Destination destination in waiting)
            {
                if (destination.CandidateIndices.Count < demandByWorld[destination.World])
                    return false;
            }
            return true;
        }

        private bool TryGetOpenDestinations(CritterEntry entry, out int cell, out List<Destination> matches)
        {
            // Pickupable keeps its cell up to date on movement, which avoids a transform read.
            cell = CurrentCell(entry);
            int world = Grid.IsValidCell(cell) ? Grid.WorldIdx[cell] : -1;
            matches = null;
            if (world < 0 || !destinationsByWorldAndTag.TryGetValue((world, entry.Prefab.PrefabTag), out matches))
                return false;
            foreach (Destination destination in matches)
            {
                if (destination.Remaining > 0)
                    return true;
            }
            return false;
        }

        private void RefreshDestinations()
        {
            destinations.Clear();
            foreach (Destination destination in dropOffs)
            {
                CreatureDeliveryPoint point = destination.Point;
                if (point == null || !point.isSpawned)
                {
                    destinationIndexesDirty |= destination.Indexed;
                    destination.Indexed = false;
                    continue;
                }
                BaggableCritterCapacityTracker capacity = point.critterCapacity;
                int cell = Grid.OffsetCell(Grid.PosToCell(point), capacity.cavityOffset);
                if (!Grid.IsValidCell(cell))
                {
                    destinationIndexesDirty |= destination.Indexed;
                    destination.Indexed = false;
                    continue;
                }
                CavityInfo room = Game.Instance.roomProber.GetCavityForCell(cell);
                if (room == null)
                {
                    destinationIndexesDirty |= destination.Indexed;
                    destination.Indexed = false;
                    continue;
                }
                capacity.RefreshCreatureCount();
                destinationIndexesDirty |= !destination.Indexed || destination.Room != room ||
                    destination.World != Grid.WorldIdx[cell];
                destination.Indexed = true;
                destination.Room = room;
                destination.Tags = destination.Filter.GetTags();
                destination.Priority = destination.Prioritizable.GetMasterPriority();
                destination.World = Grid.WorldIdx[cell];
                destination.Remaining = CreatureDeliveryPoint.States.ShouldBeOn(point.smi) &&
                    MinionGroupProber.Get().IsReachable(destination.Storage)
                    ? capacity.creatureLimit - capacity.storedCreatureCount : 0;
                destination.CandidateIndices = null;
                destinations.Add(destination);
            }
            destinations.Sort((left, right) => right.Priority.CompareTo(left.Priority));
            if (destinationIndexesDirty)
            {
                ClearDestinationIndexes();
                IndexDestinations();
                destinationIndexesDirty = false;
                // New, moved, or refiltered drop-offs change which critters are usable or housed.
                searchGeneration++;
            }
        }

        private void ClearDestinationIndexes()
        {
            // Rebuilt only when drop-offs change, so fresh lists are cheaper than pooling.
            destinationsByWorldAndTag.Clear();
            destinationsByRoom.Clear();
        }

        private void IndexDestinations()
        {
            foreach (Destination destination in destinations)
            {
                if (!destinationsByRoom.TryGetValue(destination.Room, out List<Destination> roomDestinations))
                {
                    roomDestinations = new List<Destination>();
                    destinationsByRoom.Add(destination.Room, roomDestinations);
                }
                roomDestinations.Add(destination);

                foreach (Tag tag in destination.Tags)
                {
                    var key = (World: (int)destination.World, Tag: tag);
                    if (!destinationsByWorldAndTag.TryGetValue(key, out List<Destination> matches))
                    {
                        matches = new List<Destination>();
                        destinationsByWorldAndTag.Add(key, matches);
                    }
                    matches.Add(destination);
                }
            }
        }

        private static Candidate IndexCandidate(Candidate candidate, List<Destination> matches)
        {
            candidate.CompatibleDestinations = matches;
            foreach (Destination destination in matches)
            {
                if (destination.Remaining > 0 &&
                    (!candidate.ExcludeSourceRoom || destination.Room != candidate.Room))
                    candidate.AvailableDestinationCount++;
            }
            return candidate;
        }

        private void AddCandidate(Candidate candidate)
        {
            int candidateIndex = candidates.Count;
            candidates.Add(candidate);
            heapPositions.Add(-1);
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
                    Destination destination = FindDestination(delivery.destination);
                    if (destination != null)
                        CountDelivery(destination, prefab);
                    else
                        accountedFor.Add(prefab);
                    break;
                }
            }
            areaPickups.Clear();
        }

        private Destination FindDestination(Storage storage)
        {
            if (storage == null)
                return null;
            // Only area deliveries look this up, and there are few drop-offs.
            foreach (Destination destination in destinations)
            {
                if (destination.Storage == storage)
                    return destination;
            }
            return null;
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
                int position = heapPositions[candidateIndex];
                if (position >= 0)
                    SiftUp(position);
            }
        }

        // Any drop-off in the room accepting the species protects it, even when full or disabled.
        private bool IsProtected(CavityInfo room, Tag tag)
        {
            if (room == null || !destinationsByRoom.TryGetValue(room, out List<Destination> roomDestinations))
                return false;
            foreach (Destination destination in roomDestinations)
            {
                if (destination.Tags.Contains(tag))
                    return true;
            }
            return false;
        }

        private static bool CanRequest(CritterEntry entry)
        {
            Capturable capturable = entry.Capture;
            return capturable.IsCapturable() && !entry.Prefab.HasTag(GameTags.Dead) &&
                (entry.Movable == null || !entry.Movable.IsMarkedForMove);
        }
    }

}
