using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace SuitNetworks
{
    internal static class SuitNetworkNavigation
    {
        private static int mainThreadId;
        // Published permission snapshots are immutable, just like the dock arrays.
        private static volatile Dictionary<string, GroupAccess> groups =
            new Dictionary<string, GroupAccess>(StringComparer.Ordinal);

        private sealed class GroupAccess
        {
            private readonly SuitPermission defaultPermission;
            private readonly Dictionary<int, SuitPermission> overrides = new Dictionary<int, SuitPermission>();

            internal GroupAccess(SuitNetwork group)
            {
                defaultPermission = group.DefaultPermission;
                foreach (var entry in group.Overrides)
                {
                    if (int.TryParse(entry.Key, NumberStyles.None, CultureInfo.InvariantCulture, out int id) &&
                        SuitNetworkRules.GetDuplicantId(id) == entry.Key)
                        overrides.Add(id, entry.Value);
                }
            }

            internal bool IsAllowed(int duplicantId)
            {
                return SuitNetworkRules.IsAllowed(defaultPermission,
                    overrides.TryGetValue(duplicantId, out SuitPermission value) ? value : (SuitPermission?)null);
            }
        }

        internal static bool HasGroups { get { return groups.Count != 0; } }

        internal static bool ShouldUpdateDocks
        {
            get
            {
                return Thread.CurrentThread.ManagedThreadId == mainThreadId && HasGroups;
            }
        }

        internal static void BeginWorld()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
            PublishWorldGrid(rocketSnapshot.RocketInteriors);
        }

        // One-item arrays are shared by route steps, so pathfinding does not allocate per step.
        private static readonly ConcurrentDictionary<int, PickupChoice[]> pickups =
            new ConcurrentDictionary<int, PickupChoice[]>();
        private static readonly ConcurrentDictionary<int,
            (string SuitType, string GroupId, bool Available, bool HasUsableSuit)[]> docks =
            new ConcurrentDictionary<int, (string, string, bool, bool)[]>();
        private static readonly Dictionary<int, CellDockSnapshot> rocketDocksByCell =
            new Dictionary<int, CellDockSnapshot>();
        private static readonly Dictionary<int, Dictionary<RocketDockKey, int>> rocketDockCounts =
            new Dictionary<int, Dictionary<RocketDockKey, int>>();
        private static volatile RocketPathSnapshot rocketSnapshot = RocketPathSnapshot.Empty;

        private readonly struct RocketDockKey : IEquatable<RocketDockKey>
        {
            internal readonly string SuitType;
            internal readonly string GroupId;

            internal RocketDockKey(string suitType, string groupId)
            {
                SuitType = suitType;
                GroupId = groupId;
            }

            public bool Equals(RocketDockKey other)
            {
                return string.Equals(SuitType, other.SuitType, StringComparison.Ordinal) &&
                    string.Equals(GroupId, other.GroupId, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is RocketDockKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((SuitType == null ? 0 : StringComparer.Ordinal.GetHashCode(SuitType)) * 397) ^
                        (GroupId == null ? 0 : StringComparer.Ordinal.GetHashCode(GroupId));
                }
            }
        }

        private sealed class RocketPathSnapshot
        {
            internal static readonly RocketPathSnapshot Empty = new RocketPathSnapshot(
                Array.Empty<byte>(), new bool[256], new Dictionary<int, HashSet<RocketDockKey>>());

            internal readonly byte[] WorldByCell;
            internal readonly bool[] RocketInteriors;
            internal readonly Dictionary<int, HashSet<RocketDockKey>> RocketDocks;

            internal RocketPathSnapshot(byte[] worldByCell, bool[] rocketInteriors,
                Dictionary<int, HashSet<RocketDockKey>> rocketDocks)
            {
                WorldByCell = worldByCell;
                RocketInteriors = rocketInteriors;
                RocketDocks = rocketDocks;
            }
        }

        private sealed class CellDockSnapshot
        {
            internal int World;
            internal HashSet<RocketDockKey> Keys;

            internal CellDockSnapshot(int world, HashSet<RocketDockKey> keys)
            {
                World = world;
                Keys = keys;
            }
        }

        private readonly struct CheckpointSnapshot
        {
            internal readonly Dictionary<string, GroupAccess> Permissions;
            internal readonly (string SuitType, string GroupId, bool Available, bool HasUsableSuit)[] Docks;

            internal CheckpointSnapshot(int cell, Dictionary<string, GroupAccess> permissions)
            {
                Permissions = permissions;
                docks.TryGetValue(cell, out Docks);
            }
        }

        private readonly struct RocketFilter
        {
            internal readonly Dictionary<string, GroupAccess> Permissions;
            internal readonly HashSet<RocketDockKey> Docks;

            internal RocketFilter(Dictionary<string, GroupAccess> permissions, HashSet<RocketDockKey> docks)
            {
                Permissions = permissions;
                Docks = docks;
            }
        }

        [ThreadStatic]
        private static RouteSearch routeSearch;
        [ThreadStatic]
        private static RouteSearch spareSearch;

        internal static bool IsPlanningRoute { get { return routeSearch != null; } }

        internal sealed class RouteSearch
        {
            internal bool Sequential;
            internal readonly Dictionary<(int Cell, NavType NavType), PickupChoice[]> States =
                new Dictionary<(int, NavType), PickupChoice[]>();
        }

        internal readonly struct PickupChoice
        {
            internal readonly string SuitType;
            internal readonly string GroupId;

            internal PickupChoice(string suitType, string groupId)
            {
                SuitType = suitType;
                GroupId = groupId;
            }
        }

        internal static RouteSearch BeginRouteSearch(bool sequential = false)
        {
            RouteSearch previous = routeSearch;
            routeSearch = HasGroups ? spareSearch ?? new RouteSearch() : null;
            spareSearch = null;
            if (routeSearch != null)
                routeSearch.Sequential = sequential;
            return previous;
        }

        internal static void EndRouteSearch(RouteSearch previous)
        {
            if (routeSearch != null)
            {
                routeSearch.States.Clear();
                spareSearch = routeSearch;
            }
            routeSearch = previous;
        }

        internal static bool CheckRouteStep(int duplicantId, PathFinder.PotentialPath path,
            int fromCell, NavType fromNavType, out PickupChoice[] choices)
        {
            choices = null;
            if (routeSearch == null || !path.HasFlag(PathFinder.PotentialPath.Flags.PerformSuitChecks))
                return true;

            bool wearingSuit = path.HasAnyFlag(PathFinder.PotentialPath.Flags.HasAtmoSuit |
                PathFinder.PotentialPath.Flags.HasJetPack | PathFinder.PotentialPath.Flags.HasLeadSuit |
                PathFinder.PotentialPath.Flags.HasOxygenMask);
            // Pickup choices only matter while a suit is worn.
            // ValidatePath candidates carry the source nav type, so only cell order identifies their state.
            if (wearingSuit &&
                !routeSearch.States.TryGetValue((fromCell, routeSearch.Sequential ? default : fromNavType), out choices))
                pickups.TryGetValue(duplicantId, out choices);
            var permissions = groups;
            // Rocket boarding ends inside the door, so no checkpoint would check the suit's return.
            RocketPathSnapshot rockets = rocketSnapshot;
            if (choices != null && EntersRocket(rockets, fromCell, path.cell, out int rocket))
            {
                rockets.RocketDocks.TryGetValue(rocket, out HashSet<RocketDockKey> rocketDocks);
                choices = KeepChoices(choices, new RocketFilter(permissions, rocketDocks), CanEnterRocket);
                if (choices.Length == 0)
                    return false;
            }
            if (!Grid.TryGetSuitMarkerFlags(fromCell, out Grid.SuitMarker.Flags flags, out var pathFlags) ||
                (flags & Grid.SuitMarker.Flags.Operational) == 0)
                return true;

            var checkpoint = new CheckpointSnapshot(fromCell, permissions);
            if (SuitMarker.DoesTraversalDirectionRequireSuit(fromCell, path.cell, flags))
            {
                if (wearingSuit)
                {
                    // Without a known pickup, only the suit type can be checked.
                    if (choices == null)
                        return !(checkpoint.Docks != null && checkpoint.Docks.Length == 0) &&
                            ((path.flags & pathFlags) != 0 || !HasGroupedDock(checkpoint));
                    choices = KeepChoices(choices, checkpoint, CanWearThrough);
                    return choices.Length != 0;
                }
                if (checkpoint.Docks != null)
                {
                    var attached = checkpoint.Docks;
                    string suitType = SuitType(pathFlags);
                    // Count first so the published array is the only allocation.
                    int count = 0;
                    foreach (var dock in attached)
                    {
                        if (CanPickUp(dock, suitType, permissions, duplicantId))
                            count++;
                    }
                    if (count == 0)
                    {
                        choices = Array.Empty<PickupChoice>();
                        return false;
                    }
                    choices = new PickupChoice[count];
                    count = 0;
                    foreach (var dock in attached)
                    {
                        if (CanPickUp(dock, suitType, permissions, duplicantId))
                            choices[count++] = new PickupChoice(suitType, dock.GroupId);
                    }
                    return true;
                }
                return true;
            }

            if (wearingSuit && choices != null)
            {
                bool compatible = false;
                string suitType = SuitType(pathFlags);
                bool requiresVacancy = (flags & Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable) != 0;
                foreach (PickupChoice choice in choices)
                {
                    if (choice.SuitType == suitType && CanReturn(choice, checkpoint, requiresVacancy))
                    {
                        compatible = true;
                        break;
                    }
                }
                if (!compatible)
                    return false;
            }
            choices = null;
            return true;
        }

        private static bool CanPickUp((string SuitType, string GroupId, bool Available, bool HasUsableSuit) dock,
            string suitType, Dictionary<string, GroupAccess> permissions, int duplicantId)
        {
            return dock.SuitType == suitType && dock.HasUsableSuit &&
                (dock.GroupId == null || !permissions.TryGetValue(dock.GroupId, out GroupAccess group) ||
                    group.IsAllowed(duplicantId));
        }

        [ThreadStatic]
        private static PickupChoice[] keptScratch;
        [ThreadStatic]
        private static int keptScratchUsed;

        // Returns the same array when every choice is kept, which is the usual case.
        // Each choice is tested once: the main thread can publish new snapshots between two passes.
        // Kept choices go to a reused per-thread buffer, so only a partial match allocates, and exactly once.
        internal static PickupChoice[] KeepChoices<TState>(PickupChoice[] choices, TState state,
            Func<PickupChoice, TState, bool> keep)
        {
            if (keptScratchUsed != 0)
            {
                Array.Clear(keptScratch, 0, keptScratchUsed);
                keptScratchUsed = 0;
            }
            PickupChoice[] scratch = null;
            int kept = 0;
            for (int i = 0; i < choices.Length; i++)
            {
                PickupChoice choice = choices[i];
                if (keep(choice, state))
                {
                    if (scratch != null)
                    {
                        scratch[kept] = choice;
                        keptScratchUsed = kept + 1;
                    }
                    kept++;
                }
                else if (scratch == null)
                {
                    scratch = keptScratch;
                    if (scratch == null || scratch.Length < choices.Length)
                        keptScratch = scratch = new PickupChoice[choices.Length];
                    Array.Copy(choices, scratch, kept);
                    keptScratchUsed = kept;
                }
            }
            if (scratch == null)
                return choices;
            if (kept == 0)
                return Array.Empty<PickupChoice>();
            var result = new PickupChoice[kept];
            Array.Copy(scratch, result, kept);
            Array.Clear(scratch, 0, keptScratchUsed);
            keptScratchUsed = 0;
            return result;
        }

        internal static void SetRocketInterior(int world, bool interior)
        {
            bool[] current = rocketSnapshot.RocketInteriors;
            bool[] updated = current;
            if (world >= 0 && world < current.Length && current[world] != interior)
            {
                updated = (bool[])current.Clone();
                updated[world] = interior;
            }
            PublishWorldGrid(updated);
        }

        internal static bool IsRocketInterior(int world)
        {
            bool[] interiors = rocketSnapshot.RocketInteriors;
            return world >= 0 && world < interiors.Length && interiors[world];
        }

        private static bool EntersRocket(RocketPathSnapshot snapshot, int fromCell, int toCell, out int rocket)
        {
            byte[] worlds = snapshot.WorldByCell;
            if ((uint)fromCell >= (uint)worlds.Length || (uint)toCell >= (uint)worlds.Length)
            {
                rocket = 0;
                return false;
            }
            rocket = worlds[toCell];
            return worlds[fromCell] != rocket && rocket >= 0 &&
                rocket < snapshot.RocketInteriors.Length && snapshot.RocketInteriors[rocket];
        }

        // A grouped suit may only be carried into a rocket that has a checkpoint dock for it.
        private static bool CanEnterRocket(PickupChoice pickup, RocketFilter filter)
        {
            if (pickup.GroupId == null || !filter.Permissions.ContainsKey(pickup.GroupId))
                return true;
            return filter.Docks != null &&
                filter.Docks.Contains(new RocketDockKey(pickup.SuitType, pickup.GroupId));
        }

        internal static void AcceptRouteStep(PathFinder.PotentialPath path, PickupChoice[] choices)
        {
            if (routeSearch != null)
                routeSearch.States[(path.cell, routeSearch.Sequential ? default : path.navType)] = choices;
        }

        private static string SuitType(PathFinder.PotentialPath.Flags flags)
        {
            if ((flags & PathFinder.PotentialPath.Flags.HasJetPack) != 0)
                return "Jet";
            if ((flags & PathFinder.PotentialPath.Flags.HasLeadSuit) != 0)
                return "Lead";
            return "Atmo";
        }

        internal static void RecordPickup(int duplicantId, string suitType, string groupId)
        {
            pickups[duplicantId] = new[] { new PickupChoice(suitType, groupId) };
        }

        internal static void ForgetPickup(int duplicantId)
        {
            pickups.TryRemove(duplicantId, out _);
        }

        internal static bool CanPickUpAt(int duplicantId, int cell)
        {
            // Until the first checkpoint refresh, the action-time check still enforces permissions.
            if (!docks.TryGetValue(cell, out var attached))
                return true;

            var permissions = groups;
            bool hasAssignedDock = false;
            foreach (var dock in attached)
            {
                if (dock.GroupId != null && permissions.ContainsKey(dock.GroupId))
                    hasAssignedDock = true;
                if (dock.HasUsableSuit && (dock.GroupId == null ||
                    !permissions.TryGetValue(dock.GroupId, out GroupAccess group) || group.IsAllowed(duplicantId)))
                    return true;
            }
            return !hasAssignedDock;
        }

        internal static bool CanReturnAt(int duplicantId, int cell, bool checkpointRequiresVacancy)
        {
            if (!pickups.TryGetValue(duplicantId, out PickupChoice[] pickup))
                return true;
            return CanReturn(pickup[0], new CheckpointSnapshot(cell, groups), checkpointRequiresVacancy);
        }

        private static bool HasGroupedDock(CheckpointSnapshot checkpoint)
        {
            var attached = checkpoint.Docks;
            if (attached == null)
                return false;
            var permissions = checkpoint.Permissions;
            foreach (var dock in attached)
            {
                if (dock.GroupId != null && permissions.ContainsKey(dock.GroupId))
                    return true;
            }
            return false;
        }

        // A worn suit may pass a checkpoint outward only if it could come back through it.
        private static bool CanWearThrough(PickupChoice pickup, CheckpointSnapshot checkpoint)
        {
            var permissions = checkpoint.Permissions;
            string pickupGroup = pickup.GroupId != null && permissions.ContainsKey(pickup.GroupId)
                ? pickup.GroupId : null;
            // Until the first checkpoint refresh, match CanReturn and only trust unassigned suits.
            var attached = checkpoint.Docks;
            if (attached == null)
                return pickupGroup == null;
            if (attached.Length == 0)
                return false;
            bool groupedCheckpoint = false;
            foreach (var dock in attached)
            {
                string dockGroup = dock.GroupId != null && permissions.ContainsKey(dock.GroupId)
                    ? dock.GroupId : null;
                if (dock.SuitType == pickup.SuitType && dockGroup == pickupGroup)
                    return true;
                groupedCheckpoint |= dockGroup != null;
            }
            return pickupGroup == null && !groupedCheckpoint;
        }

        private static bool CanReturn(PickupChoice pickup, CheckpointSnapshot checkpoint, bool checkpointRequiresVacancy)
        {
            var permissions = checkpoint.Permissions;
            string pickupGroup = pickup.GroupId != null && permissions.ContainsKey(pickup.GroupId)
                ? pickup.GroupId : null;
            if (pickupGroup == null && permissions.Count == 0)
                return true;
            var attached = checkpoint.Docks;
            if (attached == null)
                return pickupGroup == null;

            bool requireVacancy = pickupGroup == null
                ? checkpointRequiresVacancy
                : SuitNetworkRules.RequiresReturnVacancy(checkpointRequiresVacancy);
            foreach (var dock in attached)
            {
                string dockGroup = dock.GroupId != null && permissions.ContainsKey(dock.GroupId)
                    ? dock.GroupId : null;
                if (dock.SuitType == pickup.SuitType && dockGroup == pickupGroup &&
                    (!requireVacancy || dock.Available))
                    return true;
            }
            return false;
        }

        internal static bool CanCompleteRoute(string suitType, string groupId, int pickupCell,
            IList<PathFinder.Path.Node> path)
        {
            if (path == null)
                return true;
            var permissions = groups;
            int start = 0;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                if (path[i].cell == pickupCell)
                {
                    start = i + 1;
                    break;
                }
            }
            for (int i = start; i + 1 < path.Count; i++)
            {
                int cell = path[i].cell;
                if (!Grid.TryGetSuitMarkerFlags(cell, out Grid.SuitMarker.Flags flags, out var pathFlags) ||
                    (flags & Grid.SuitMarker.Flags.Operational) == 0)
                    continue;
                bool outward = SuitMarker.DoesTraversalDirectionRequireSuit(cell, path[i + 1].cell, flags);
                var checkpoint = new CheckpointSnapshot(cell, permissions);
                if (outward && !CanWearThrough(new PickupChoice(suitType, groupId), checkpoint))
                    return false;
                if (!outward)
                    return suitType == SuitType(pathFlags) &&
                        CanReturn(new PickupChoice(suitType, groupId), checkpoint,
                            (flags & Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable) != 0);
            }
            return true;
        }

        // Published arrays are immutable: pathfinding reads them from worker threads.
        internal static void UpdateDocks(int cell,
            IList<(string SuitType, string GroupId, bool Available, bool HasUsableSuit)> attached)
        {
            if (docks.TryGetValue(cell, out var previous) && previous.Length == attached.Count)
            {
                int index = 0;
                while (index < previous.Length && previous[index] == attached[index])
                    index++;
                if (index == previous.Length)
                {
                    // Ungrouped checkpoints never get an index entry; skip building an empty key set.
                    if (!rocketDocksByCell.ContainsKey(cell) && HasGroupId(previous))
                        UpdateRocketDockIndex(cell, RocketDockKeys(previous));
                    return;
                }
            }
            var snapshot = new (string, string, bool, bool)[attached.Count];
            attached.CopyTo(snapshot, 0);
            docks[cell] = snapshot;
            HashSet<RocketDockKey> keys = RocketDockKeys(snapshot);
            if (keys != null)
                UpdateRocketDockIndex(cell, keys);
            else
                RemoveRocketDockIndex(cell);
        }

        internal static void RemoveMarker(int cell)
        {
            docks.TryRemove(cell, out _);
            RemoveRocketDockIndex(cell);
        }

        private static bool HasGroupId((string SuitType, string GroupId, bool Available, bool HasUsableSuit)[] attached)
        {
            foreach (var dock in attached)
            {
                if (dock.GroupId != null)
                    return true;
            }
            return false;
        }

        private static HashSet<RocketDockKey> RocketDockKeys(
            IList<(string SuitType, string GroupId, bool Available, bool HasUsableSuit)> attached)
        {
            HashSet<RocketDockKey> keys = null;
            foreach (var dock in attached)
            {
                if (dock.GroupId != null)
                {
                    if (keys == null)
                        keys = new HashSet<RocketDockKey>();
                    keys.Add(new RocketDockKey(dock.SuitType, dock.GroupId));
                }
            }
            return keys;
        }

        private static void UpdateRocketDockIndex(int cell, HashSet<RocketDockKey> keys)
        {
            byte[] worlds = rocketSnapshot.WorldByCell;
            int world = (uint)cell < (uint)worlds.Length ? worlds[cell] : -1;
            rocketDocksByCell.TryGetValue(cell, out CellDockSnapshot previous);
            if (previous != null && previous.World == world && previous.Keys.SetEquals(keys))
                return;

            if (previous != null)
                AdjustRocketDockCounts(previous.World, previous.Keys, -1);
            if (keys.Count == 0)
                rocketDocksByCell.Remove(cell);
            else
                rocketDocksByCell[cell] = new CellDockSnapshot(world, keys);
            if (previous != null && previous.World != world)
                PublishRocketDockWorld(previous.World);
            if (keys.Count != 0)
            {
                AdjustRocketDockCounts(world, keys, 1);
                PublishRocketDockWorld(world);
            }
            else if (previous != null && previous.World == world)
                PublishRocketDockWorld(world);
        }

        private static void RemoveRocketDockIndex(int cell)
        {
            if (!rocketDocksByCell.TryGetValue(cell, out CellDockSnapshot previous))
                return;
            rocketDocksByCell.Remove(cell);
            AdjustRocketDockCounts(previous.World, previous.Keys, -1);
            PublishRocketDockWorld(previous.World);
        }

        private static void AdjustRocketDockCounts(int world, HashSet<RocketDockKey> keys, int delta)
        {
            if (world < 0)
                return;
            if (!rocketDockCounts.TryGetValue(world, out Dictionary<RocketDockKey, int> counts))
            {
                if (delta < 0)
                    return;
                counts = new Dictionary<RocketDockKey, int>();
                rocketDockCounts.Add(world, counts);
            }
            foreach (RocketDockKey key in keys)
            {
                counts.TryGetValue(key, out int count);
                count += delta;
                if (count > 0)
                    counts[key] = count;
                else
                    counts.Remove(key);
            }
            if (counts.Count == 0)
                rocketDockCounts.Remove(world);
        }

        private static void PublishRocketDockWorld(int world)
        {
            RocketPathSnapshot current = rocketSnapshot;
            var published = new Dictionary<int, HashSet<RocketDockKey>>(current.RocketDocks);
            if (rocketDockCounts.TryGetValue(world, out Dictionary<RocketDockKey, int> counts))
                published[world] = new HashSet<RocketDockKey>(counts.Keys);
            else
                published.Remove(world);
            rocketSnapshot = new RocketPathSnapshot(current.WorldByCell, current.RocketInteriors, published);
        }

        private static void PublishWorldGrid(bool[] interiors)
        {
            byte[] current = Grid.WorldIdx;
            byte[] snapshot = current == null ? Array.Empty<byte>() : (byte[])current.Clone();

            rocketDockCounts.Clear();
            foreach (KeyValuePair<int, CellDockSnapshot> entry in rocketDocksByCell)
            {
                entry.Value.World = (uint)entry.Key < (uint)snapshot.Length
                    ? snapshot[entry.Key]
                    : -1;
            }
            foreach (KeyValuePair<int, CellDockSnapshot> entry in rocketDocksByCell)
                AdjustRocketDockCounts(entry.Value.World, entry.Value.Keys, 1);
            var published = new Dictionary<int, HashSet<RocketDockKey>>();
            foreach (KeyValuePair<int, Dictionary<RocketDockKey, int>> world in rocketDockCounts)
                published[world.Key] = new HashSet<RocketDockKey>(world.Value.Keys);
            rocketSnapshot = new RocketPathSnapshot(snapshot, interiors, published);
        }

        // Publish permissions independently of duplicant restoration: either can load first.
        internal static void SetGroups(IEnumerable<SuitNetwork> networks)
        {
            var snapshot = new Dictionary<string, GroupAccess>(StringComparer.Ordinal);
            foreach (SuitNetwork group in networks)
                snapshot.Add(group.Id, new GroupAccess(group));
            groups = snapshot;
        }

        internal static void Clear()
        {
            pickups.Clear();
            docks.Clear();
            rocketDocksByCell.Clear();
            rocketDockCounts.Clear();
            rocketSnapshot = RocketPathSnapshot.Empty;
            groups = new Dictionary<string, GroupAccess>(StringComparer.Ordinal);
        }
    }
}
