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

        private static readonly ConcurrentDictionary<int, (string SuitType, string GroupId)> pickups =
            new ConcurrentDictionary<int, (string, string)>();
        private static readonly ConcurrentDictionary<int,
            (string SuitType, string GroupId, bool Available, bool HasUsableSuit)[]> docks =
            new ConcurrentDictionary<int, (string, string, bool, bool)[]>();

        internal static void RecordPickup(int duplicantId, string suitType, string groupId)
        {
            pickups[duplicantId] = (suitType, groupId);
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
            if (!pickups.TryGetValue(duplicantId, out var pickup))
                return true;
            var permissions = groups;
            string pickupGroup = pickup.GroupId != null && permissions.ContainsKey(pickup.GroupId)
                ? pickup.GroupId : null;
            if (pickupGroup == null && permissions.Count == 0)
                return true;
            if (!docks.TryGetValue(cell, out var attached))
                return pickupGroup == null;

            if (pickupGroup == null)
            {
                bool hasAssignedDock = false;
                bool hasUnassignedDock = false;
                bool hasVacantUnassignedDock = false;
                foreach (var dock in attached)
                {
                    if (dock.GroupId == null || !permissions.ContainsKey(dock.GroupId))
                    {
                        hasUnassignedDock = true;
                        hasVacantUnassignedDock |= dock.Available;
                    }
                    else
                        hasAssignedDock = true;
                }
                return !hasAssignedDock ||
                    (hasUnassignedDock && (!checkpointRequiresVacancy || hasVacantUnassignedDock));
            }

            bool requireVacancy = SuitNetworkRules.RequiresReturnVacancy(checkpointRequiresVacancy);
            foreach (var dock in attached)
            {
                if (dock.SuitType == pickup.SuitType && dock.GroupId == pickupGroup &&
                    (!requireVacancy || dock.Available))
                    return true;
            }
            return false;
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
