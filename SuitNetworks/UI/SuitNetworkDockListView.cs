using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal sealed class SuitNetworkDockListView
    {
        private sealed class StationEntry
        {
            internal string WorldName;
            internal string SuitType;
            internal int X;
            internal int Y;
            internal Vector3 Position;
        }

        private readonly List<GameObject> rows = new List<GameObject>();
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
            SuitNetworkUI.ClearRows(rows);
            if (listContents == null)
                return;

            List<StationEntry> stations = string.IsNullOrEmpty(networkId)
                ? new List<StationEntry>()
                : GetStations(networkId);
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
                    Text = station.SuitType + " dock (" + station.X + ", " + station.Y + ")",
                    ToolTip = "Center the camera on this dock",
                    FlexSize = new Vector2(1, 0)
                }.SetKleiBlueStyle();
                row.OnClick += source => GoToStation(station);
                SuitNetworkUI.AddRow(listContents, rows, row.Build());
            }
        }

        internal int GetStationCount(string networkId)
        {
            return GetStations(networkId).Count;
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
            if (CameraController.Instance != null)
                CameraController.Instance.CameraGoTo(station.Position);
            else
                Debug.LogWarning("Cannot navigate to the suit dock because the camera is unavailable.");
        }

        private static List<StationEntry> GetStations(string networkId)
        {
            var stations = new List<StationEntry>();
            if (ClusterManager.Instance == null || Grid.WorldIdx == null)
                return stations;

            for (int i = 0; i < Components.BuildingCompletes.Count; i++)
            {
                BuildingComplete building = Components.BuildingCompletes[i];
                if (building == null || building.GetComponent<SuitLocker>() == null)
                    continue;
                SuitDockAssignment assignment = building.GetComponent<SuitDockAssignment>();
                if (assignment == null || assignment.GroupId != networkId)
                    continue;

                int cell = Grid.PosToCell(building.gameObject);
                if (cell < 0 || cell >= Grid.WorldIdx.Length)
                    continue;
                int worldId = Grid.WorldIdx[cell];
                if (worldId == byte.MaxValue)
                    continue;
                Grid.CellToXY(cell, out int x, out int y);
                WorldContainer world = ClusterManager.Instance.GetWorld(worldId);
                if (world == null)
                    continue;
                AsteroidGridEntity asteroid = world.GetComponent<AsteroidGridEntity>();
                string worldName = asteroid == null ? "World " + worldId : asteroid.Name;
                x -= world.WorldOffset.x;
                y -= world.WorldOffset.y;
                stations.Add(new StationEntry
                {
                    WorldName = worldName,
                    SuitType = assignment.SuitType,
                    X = x,
                    Y = y,
                    Position = building.transform.position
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
    }
}
