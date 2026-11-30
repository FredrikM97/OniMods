using System.Collections.Generic;
using KSerialization;

namespace DuplicantFootprints
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class CellFootprints
    {
        [Serialize] public int Crossings;
        [Serialize] public float Seconds;
        [Serialize] public float MovingSeconds;
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class CycleFootprints
    {
        [Serialize] public Dictionary<int, CellFootprints> Cells = new Dictionary<int, CellFootprints>();

        internal Dictionary<int, Totals> WorldTotals;
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class DuplicantFootprintHistory
    {
        [Serialize] public Dictionary<int, CycleFootprints> Cycles = new Dictionary<int, CycleFootprints>();
    }

    internal readonly struct Totals
    {
        internal readonly int Crossings;
        internal readonly float Seconds;
        internal readonly float MovingSeconds;

        internal float MovingPercent => Seconds > 0f ? 100f * MovingSeconds / Seconds : 0f;

        internal Totals(int crossings, float seconds, float movingSeconds)
        {
            Crossings = crossings;
            Seconds = seconds;
            MovingSeconds = movingSeconds;
        }

        internal Totals Add(Totals other)
        {
            return new Totals(Crossings + other.Crossings, Seconds + other.Seconds,
                MovingSeconds + other.MovingSeconds);
        }

        internal static Totals From(CellFootprints cell)
        {
            return new Totals(cell.Crossings, cell.Seconds, cell.MovingSeconds);
        }
    }

    internal sealed class Snapshot
    {
        internal static readonly Snapshot Empty =
            new Snapshot(new Dictionary<int, Totals>(), -1, null, -1);

        internal IReadOnlyDictionary<int, Totals> Cells { get; }
        internal Totals Totals { get; }
        internal long Revision { get; }
        internal int? DuplicantId { get; }
        internal int WorldId { get; }
        internal float PeakCrossings { get; }
        internal float PeakSeconds { get; }

        internal Snapshot(Dictionary<int, Totals> cells, long revision, int? duplicantId, int worldId)
        {
            Cells = cells;
            Revision = revision;
            DuplicantId = duplicantId;
            WorldId = worldId;
            Totals totals = default;
            foreach (Totals cell in cells.Values)
            {
                totals = totals.Add(cell);
                if (cell.Crossings > PeakCrossings)
                    PeakCrossings = cell.Crossings;
                if (cell.Seconds > PeakSeconds)
                    PeakSeconds = cell.Seconds;
            }
            Totals = totals;
        }

        internal float Peak(bool timeSpent)
        {
            return timeSpent ? PeakSeconds : PeakCrossings;
        }
    }
}
