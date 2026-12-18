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
        }

        // One-item arrays are shared by route steps, so pathfinding does not allocate per step.
        private static readonly ConcurrentDictionary<int, PickupChoice[]> pickups =
            new ConcurrentDictionary<int, PickupChoice[]>();
        private static readonly ConcurrentDictionary<int,
            (string SuitType, string GroupId, bool Available, bool HasUsableSuit)[]> docks =
            new ConcurrentDictionary<int, (string, string, bool, bool)[]>();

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
            // Rocket boarding ends inside the door, so no checkpoint would check the suit's return.
            if (choices != null && EntersRocket(fromCell, path.cell, out int rocket))
            {
                choices = KeepChoices(choices, rocket, CanEnterRocket);
                if (choices.Length == 0)
                    return false;
            }
            if (!Grid.TryGetSuitMarkerFlags(fromCell, out Grid.SuitMarker.Flags flags, out var pathFlags) ||
                (flags & Grid.SuitMarker.Flags.Operational) == 0)
                return true;

            if (SuitMarker.DoesTraversalDirectionRequireSuit(fromCell, path.cell, flags))
            {
                if (wearingSuit)
                {
                    // Without a known pickup, only the suit type can be checked.
                    if (choices == null)
                        return !(docks.TryGetValue(fromCell, out var known) && known.Length == 0) &&
                            ((path.flags & pathFlags) != 0 || !HasGroupedDock(fromCell));
                    choices = KeepChoices(choices, fromCell, CanWearThrough);
                    return choices.Length != 0;
                }
                if (docks.TryGetValue(fromCell, out var attached))
                {
                    var permissions = groups;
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
                foreach (PickupChoice choice in choices)
                {
                    if (choice.SuitType == SuitType(pathFlags) &&
                        CanReturn(choice, fromCell,
                            (flags & Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable) != 0))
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

        // Returns the same array when every choice is kept, which is the usual case.
        private static PickupChoice[] KeepChoices(PickupChoice[] choices, int target,
            Func<PickupChoice, int, bool> keep)
        {
            int kept = 0;
            foreach (PickupChoice choice in choices)
            {
                if (keep(choice, target))
                    kept++;
            }
            if (kept == choices.Length)
                return choices;
            if (kept == 0)
                return Array.Empty<PickupChoice>();
            var result = new PickupChoice[kept];
            kept = 0;
            foreach (PickupChoice choice in choices)
            {
                if (keep(choice, target))
                    result[kept++] = choice;
            }
            return result;
        }

        // Indexed by world id. Rocket interiors are written on the main thread and read by pathfinding.
        private static readonly bool[] rocketInteriors = new bool[256];

        internal static void SetRocketInterior(int world, bool interior)
        {
            if (world >= 0 && world < rocketInteriors.Length)
                rocketInteriors[world] = interior;
        }

        internal static bool IsRocketInterior(int world)
        {
            return world >= 0 && world < rocketInteriors.Length && rocketInteriors[world];
        }

        private static bool EntersRocket(int fromCell, int toCell, out int rocket)
        {
            byte[] worlds = Grid.WorldIdx;
            rocket = worlds == null ? 0 : worlds[toCell];
            return worlds != null && worlds[fromCell] != rocket && rocketInteriors[rocket];
        }

        // A grouped suit may only be carried into a rocket that has a checkpoint dock for it.
        private static bool CanEnterRocket(PickupChoice pickup, int rocket)
        {
            if (pickup.GroupId == null || !groups.ContainsKey(pickup.GroupId))
                return true;
            byte[] worlds = Grid.WorldIdx;
            foreach (var entry in docks)
            {
                if (worlds[entry.Key] != rocket)
                    continue;
                foreach (var dock in entry.Value)
                {
                    if (dock.SuitType == pickup.SuitType && dock.GroupId == pickup.GroupId)
                        return true;
                }
            }
            return false;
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
            return CanReturn(pickup[0], cell, checkpointRequiresVacancy);
        }

        private static bool HasGroupedDock(int cell)
        {
            if (!docks.TryGetValue(cell, out var attached))
                return false;
            var permissions = groups;
            foreach (var dock in attached)
            {
                if (dock.GroupId != null && permissions.ContainsKey(dock.GroupId))
                    return true;
            }
            return false;
        }

        // A worn suit may pass a checkpoint outward only if it could come back through it.
        private static bool CanWearThrough(PickupChoice pickup, int cell)
        {
            var permissions = groups;
            string pickupGroup = pickup.GroupId != null && permissions.ContainsKey(pickup.GroupId)
                ? pickup.GroupId : null;
            // Until the first checkpoint refresh, match CanReturn and only trust unassigned suits.
            if (!docks.TryGetValue(cell, out var attached))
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

        private static bool CanReturn(PickupChoice pickup, int cell, bool checkpointRequiresVacancy)
        {
            var permissions = groups;
            string pickupGroup = pickup.GroupId != null && permissions.ContainsKey(pickup.GroupId)
                ? pickup.GroupId : null;
            if (pickupGroup == null && permissions.Count == 0)
                return true;
            if (!docks.TryGetValue(cell, out var attached))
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
                if (outward && !CanWearThrough(new PickupChoice(suitType, groupId), cell))
                    return false;
                if (!outward)
                    return suitType == SuitType(pathFlags) &&
                        CanReturn(new PickupChoice(suitType, groupId), cell,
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
                    return;
            }
            var snapshot = new (string, string, bool, bool)[attached.Count];
            attached.CopyTo(snapshot, 0);
            docks[cell] = snapshot;
        }

        internal static void RemoveMarker(int cell)
        {
            docks.TryRemove(cell, out _);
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
            groups = new Dictionary<string, GroupAccess>(StringComparer.Ordinal);
        }
    }
}
