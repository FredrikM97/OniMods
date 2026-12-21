using System.Collections.Generic;
using UnityEngine;

namespace DuplicantFootprints
{
    internal sealed class Overlay : OverlayModes.Mode
    {
        private const float SnapshotRefreshInterval = 2f;

        internal static readonly HashedString ID = "DuplicantFootprints";
        private static readonly Dictionary<int, Color> EmptyColors = new Dictionary<int, Color>();

        // SimDebugView reads colors on worker threads. Published dictionaries are never mutated.
        private static Dictionary<int, Color> colors = EmptyColors;
        private static Snapshot displayed = Snapshot.Empty;
        private static Snapshot hoverSnapshot;
        private static int hoverCell = -1;
        private static string hoverText;

        private Snapshot lastSnapshot;
        private Snapshot lastScale;
        private float nextRefresh;
        private int lastWorld = -1;
        private int lastWindow;
        private long lastRecordCount = -1;
        private bool dirty = true;
        private bool lastTimeSpent;
        private float lastPeak = -1f;
        private float peak;
        private string subject = "Colony";
        private string viewedWorld = "";

        internal static Overlay Instance { get; private set; }
        internal Controls Controls { get; }
        internal bool Individual { get; set; }
        internal bool TimeSpent { get; set; }
        internal bool SharedScale { get; set; }

        internal Overlay()
        {
            Instance = this;
            Controls = new Controls(this);
        }

        public override HashedString ViewMode() => ID;
        public override string GetSoundName() => "Light";

        public override void Enable()
        {
            dirty = true;
            Rebuild();
        }

        public override void Disable()
        {
            Controls.Hide();
            ClearSnapshot();
            lastSnapshot = null;
            lastScale = null;
            FootprintsHistory.Instance?.Store.ReleaseViewCaches();
        }

        internal void Inspect(MinionIdentity identity)
        {
            Controls.Pin(identity);
            if (OverlayScreen.Instance.GetMode() != ID)
                OverlayScreen.Instance.ToggleOverlay(ID);
        }

        internal void Invalidate()
        {
            dirty = true;
        }

        public override void Update()
        {
            Controls.Tick();
            if (ClusterManager.Instance.activeWorldId != lastWorld || lastWindow != FootprintsOptions.Cycles)
                dirty = true;
            if (!dirty && Time.unscaledTime < nextRefresh)
                return;
            if (Rebuild() && OverlayLegend.Instance != null)
                GameApi.RefreshLegend(OverlayLegend.Instance, this);
        }

        private bool Rebuild()
        {
            nextRefresh = Time.unscaledTime + SnapshotRefreshInterval;
            int world = ClusterManager.Instance.activeWorldId;
            RosterEntry selected = Controls.Model.Selected;
            FootprintsHistory history = FootprintsHistory.Instance;
            Snapshot snapshot = history == null || (Individual && selected == null) ?
                Snapshot.Empty : history.GetSnapshot(Individual ? (int?)selected.Id : null, world);
            Snapshot scale = SharedScale && Individual && history != null ?
                history.GetSnapshot(null, world) : snapshot;
            long records = history == null ? 0 : history.Store.RecordCount;
            if (!dirty && ReferenceEquals(snapshot, lastSnapshot) && ReferenceEquals(scale, lastScale) &&
                records == lastRecordCount)
                return false;

            peak = scale.Peak(TimeSpent);
            if (!ReferenceEquals(snapshot, lastSnapshot) || TimeSpent != lastTimeSpent || peak != lastPeak)
            {
                var nextColors = new Dictionary<int, Color>(snapshot.Cells.Count);
                foreach (KeyValuePair<int, Totals> cell in snapshot.Cells)
                {
                    float value = TimeSpent ? cell.Value.Seconds : cell.Value.Crossings;
                    if (value > 0f && peak > 0f)
                        nextColors.Add(cell.Key, HeatColor(value / peak));
                }
                System.Threading.Volatile.Write(ref colors, nextColors);
            }
            displayed = snapshot;
            lastSnapshot = snapshot;
            lastScale = scale;
            lastTimeSpent = TimeSpent;
            lastPeak = peak;
            lastWorld = world;
            lastWindow = FootprintsOptions.Cycles;
            lastRecordCount = records;
            subject = !Individual ? "Colony" : selected == null ? "Choose a Duplicant" :
                selected.Name + " (pinned)";
            viewedWorld = Controls.GetWorldName(world);
            dirty = false;
            return true;
        }

        public override List<LegendEntry> GetCustomLegendData()
        {
            Totals totals = displayed.Totals;
            RosterEntry selected = Controls.Model.Selected;
            string location = Individual && selected != null ? " Pinned Duplicant's last roster location: " +
                selected.WorldName + ". Use Locate to move the camera." : "";
            string scale = SharedScale ? "Shared colony peak" : "This view's peak";
            return new List<LegendEntry>
            {
                new LegendEntry(subject + "\nViewing: " + viewedWorld,
                    "Only history in the viewed world is shown. Clicking elsewhere does not change the pinned Duplicant." +
                    location, Color.white, displaySprite: false),
                new LegendEntry("Moving time: " + totals.MovingPercent.ToString("F1") + "%",
                    totals.MovingSeconds.ToString("F1") + " s moving / " + totals.Seconds.ToString("F1") +
                    " s observed; " + totals.Crossings + " crossings. All movement, not just work commutes.",
                    Color.white, displaySprite: false),
                new LegendEntry("History: " + FootprintsOptions.Cycles + " cycles | " +
                    lastRecordCount.ToString("N0") + " records",
                    "Stored tile records across all Duplicants, worlds, and retained cycles. This is not a byte-size estimate. " +
                    "Shorter history reduces memory and save size.", Color.white, displaySprite: false),
                new LegendEntry("Low activity / black: no data",
                    "Green through yellow to red. Hover tiles for counts and seconds. Time spent samples each Duplicant's tile once per second; crossings are recorded as path cells are reached.",
                    HeatColor(0f)),
                new LegendEntry(scale + ": " + peak.ToString("F1") + (TimeSpent ? " s" : " crossings"),
                    SharedScale ? "Uses the same colony-wide maximum for every individual in this world." :
                    "Each view rescales independently. Choose Shared colony peak to compare individuals.",
                    HeatColor(1f))
            };
        }

        internal static Color GetColor(SimDebugView view, int cell)
        {
            Dictionary<int, Color> snapshot = System.Threading.Volatile.Read(ref colors);
            return snapshot.TryGetValue(cell, out Color color) ? color : Color.black;
        }

        internal static string GetHoverText(int cell)
        {
            if (ReferenceEquals(hoverSnapshot, displayed) && hoverCell == cell)
                return hoverText;
            hoverSnapshot = displayed;
            hoverCell = cell;
            hoverText = displayed.Cells.TryGetValue(cell, out Totals traffic) ?
                traffic.Crossings + " crossings | " + traffic.Seconds.ToString("F1") +
                " s here | " + traffic.MovingSeconds.ToString("F1") + " s moving" :
                "No recorded activity in this view.";
            return hoverText;
        }

        internal static void ClearSnapshot()
        {
            System.Threading.Volatile.Write(ref colors, EmptyColors);
            displayed = Snapshot.Empty;
            hoverSnapshot = null;
        }

        internal static void Reset()
        {
            ClearSnapshot();
            Instance = null;
        }

        private static Color HeatColor(float intensity)
        {
            return intensity < 0.5f ? Color.Lerp(Color.green, Color.yellow, intensity * 2f) :
                Color.Lerp(Color.yellow, Color.red, (intensity - 0.5f) * 2f);
        }
    }
}
