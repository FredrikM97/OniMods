using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal sealed class SuitNetworkDockListView
    {
        private struct StationEntry
        {
            internal int WorldId;
            internal string WorldName;
            internal string SuitType;
            internal int X;
            internal int Y;
            internal Vector3 Position;
        }

        private readonly List<GameObject> rows = new List<GameObject>();
        private readonly Dictionary<string, int> stationCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private int countsRevision = -1;
        private List<StationEntry> stations;
        private GameObject listContents;
        private ScrollRect scrollRect;

        internal GameObject Section { get; private set; }
        internal ScrollRect ScrollRect { get { return scrollRect; } }

        internal PPanel Build()
        {
            var listBuilder = new PPanel("StationList")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 4,
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go => listContents = go);
            var scroll = new PScrollPane("StationsScroll")
            {
                Child = listBuilder,
                ScrollVertical = true,
                FlexSize = new Vector2(1, 1),
                TrackSize = 12
            }.AddOnRealize(SetupScrollPane);

            var heading = new PLabel("AssignedDocksHeading")
            {
                Text = "Assigned docks",
                FlexSize = new Vector2(1, 0)
            }.SetKleiPinkColor();
            var help = new PButton("DockNavigationHelp")
            {
                Text = "?",
                ToolTip = "Select a dock row to center the camera there.",
                FlexSize = new Vector2(0, 0)
            }.SetKleiBlueStyle();
            var header = new PPanel("DockListHeader")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 6,
                FlexSize = new Vector2(1, 0)
            }.AddChild(heading).AddChild(help);

            return new PPanel("DockListView")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = Vector2.one
            }.AddChild(header).AddChild(scroll)
             .AddOnRealize(go => Section = go);
        }

        internal void Refresh(string networkId)
        {
            if (listContents == null)
                return;

            List<StationEntry> updated = string.IsNullOrEmpty(networkId)
                ? new List<StationEntry>()
                : GetStations(networkId);
            if (StationsMatch(updated))
                return;

            SuitNetworkUI.ClearRows(rows);
            stations = updated;
            if (stations.Count == 0)
            {
                SuitNetworkUI.AddMessage(
                    listContents, rows, "No docks assigned to this group.");
                return;
            }

            foreach (StationEntry station in stations)
            {
                var row = new PButton("Station_" + station.WorldName + "_" + station.SuitType +
                    "_" + station.X + "_" + station.Y)
                {
                    Text = station.WorldName + ": " + station.SuitType +
                        " dock (" + station.X + ", " + station.Y + ")",
                    ToolTip = "Center the camera on this dock",
                    FlexSize = new Vector2(1, 0)
                }.SetKleiBlueStyle();
                row.OnClick += source => GoToStation(station);
                SuitNetworkUI.AddRow(listContents, rows, row.Build());
            }
        }

        internal Dictionary<string, int> GetStationCounts()
        {
            if (ClusterManager.Instance == null || Grid.WorldIdx == null)
                return new Dictionary<string, int>(StringComparer.Ordinal);
            if (countsRevision == SuitDockAssignment.Revision)
                return stationCounts;

            stationCounts.Clear();
            foreach (SuitDockAssignment assignment in SuitDockAssignment.SpawnedDocks)
            {
                if (!TryGetStation(assignment, null, out string groupId, out _, out _))
                    continue;

                stationCounts.TryGetValue(groupId, out int count);
                stationCounts[groupId] = count + 1;
            }
            countsRevision = SuitDockAssignment.Revision;
            return stationCounts;
        }

        private bool StationsMatch(List<StationEntry> updated)
        {
            if (stations == null || stations.Count != updated.Count)
                return false;
            for (int i = 0; i < stations.Count; i++)
            {
                StationEntry previous = stations[i];
                StationEntry current = updated[i];
                if (previous.WorldId != current.WorldId || previous.WorldName != current.WorldName ||
                    previous.SuitType != current.SuitType ||
                    previous.X != current.X || previous.Y != current.Y || previous.Position != current.Position)
                    return false;
            }
            return true;
        }

        private void SetupScrollPane(GameObject scrollPane)
        {
            SuitNetworkUI.AddStencilViewportMask(scrollPane);
            scrollRect = scrollPane.GetComponent<ScrollRect>();
            if (scrollRect == null)
                throw new InvalidOperationException("PLib scroll pane has no ScrollRect.");
        }

        private static void GoToStation(StationEntry station)
        {
            CameraController camera = CameraController.Instance;
            ClusterManager cluster = ClusterManager.Instance;
            if (camera == null || cluster == null || cluster.GetWorld(station.WorldId) == null)
            {
                Debug.LogWarning("Cannot navigate to the suit dock because its world or camera is unavailable.");
                return;
            }
            if (cluster.activeWorldId == station.WorldId)
                camera.CameraGoTo(station.Position);
            else
                camera.ActiveWorldStarWipe(station.WorldId, station.Position, camera.OrthographicSize);
        }

        private static List<StationEntry> GetStations(string networkId)
        {
            var stations = new List<StationEntry>();
            if (ClusterManager.Instance == null || Grid.WorldIdx == null)
                return stations;

            foreach (SuitDockAssignment assignment in SuitDockAssignment.SpawnedDocks)
            {
                if (!TryGetStation(assignment, networkId, out _,
                    out WorldContainer world, out int cell))
                    continue;
                Grid.CellToXY(cell, out int x, out int y);
                AsteroidGridEntity asteroid = world.GetComponent<AsteroidGridEntity>();
                string worldName = asteroid == null ? "World " + Grid.WorldIdx[cell] : asteroid.Name;
                x -= world.WorldOffset.x;
                y -= world.WorldOffset.y;
                stations.Add(new StationEntry
                {
                    WorldId = Grid.WorldIdx[cell],
                    WorldName = worldName,
                    SuitType = assignment.SuitType,
                    X = x,
                    Y = y,
                    Position = assignment.transform.position
                });
            }
            stations.Sort((left, right) =>
            {
                int byWorld = StringComparer.CurrentCultureIgnoreCase.Compare(
                    left.WorldName, right.WorldName);
                if (byWorld != 0)
                    return byWorld;
                int byX = left.X.CompareTo(right.X);
                return byX != 0 ? byX : left.Y.CompareTo(right.Y);
            });
            return stations;
        }

        private static bool TryGetStation(SuitDockAssignment assignment, string networkId,
            out string groupId, out WorldContainer world, out int cell)
        {
            groupId = null;
            world = null;
            cell = Grid.InvalidCell;
            if (assignment == null)
                return false;
            groupId = assignment.GroupId;
            if (groupId == null || (networkId != null && groupId != networkId) ||
                assignment.GetComponent<SuitLocker>() == null)
                return false;

            cell = Grid.PosToCell(assignment.gameObject);
            if (cell < 0 || cell >= Grid.WorldIdx.Length)
                return false;
            int worldId = Grid.WorldIdx[cell];
            if (worldId == byte.MaxValue)
                return false;
            world = ClusterManager.Instance.GetWorld(worldId);
            return world != null;
        }
    }
}
