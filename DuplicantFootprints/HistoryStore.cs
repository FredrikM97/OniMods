using System;
using System.Collections.Generic;

namespace DuplicantFootprints
{
    internal sealed class HistoryStore
    {
        private readonly Dictionary<int, DuplicantFootprintHistory> duplicants;
        private readonly Func<int, int> getWorld;
        private readonly Dictionary<int, long> duplicantRevisions = new Dictionary<int, long>();
        private readonly List<int> expiredCycles = new List<int>();
        private readonly List<int> expiredDuplicants = new List<int>();
        private Snapshot colonyCache;
        private Snapshot individualCache;
        private Dictionary<int, Totals> colonyCells;
        private Dictionary<int, Totals> individualCells;
        private int colonyWorld;
        private int individualWorld;
        private int individualId;
        private int colonyCapacity;
        private int individualCapacity;
        private int lastCycle = -1;
        private int lastWindow;

        internal long Revision { get; private set; } = 1;
        internal long RecordCount { get; private set; }

        internal HistoryStore(Dictionary<int, DuplicantFootprintHistory> duplicants, Func<int, int> getWorld)
        {
            this.duplicants = duplicants;
            this.getWorld = getWorld;
            foreach (KeyValuePair<int, DuplicantFootprintHistory> duplicant in duplicants)
            {
                duplicantRevisions[duplicant.Key] = Revision;
                foreach (CycleFootprints cycle in duplicant.Value.Cycles.Values)
                    RecordCount += cycle.Cells.Count;
            }
        }

        internal void Record(int id, int cell, int cycle, int window, float seconds, bool moving, bool crossing)
        {
            Prune(cycle, window);
            if (!duplicants.TryGetValue(id, out DuplicantFootprintHistory duplicant))
            {
                duplicant = new DuplicantFootprintHistory();
                duplicants.Add(id, duplicant);
            }
            if (!duplicant.Cycles.TryGetValue(cycle, out CycleFootprints traffic))
            {
                traffic = new CycleFootprints();
                duplicant.Cycles.Add(cycle, traffic);
            }
            if (!traffic.Cells.TryGetValue(cell, out CellFootprints sample))
            {
                sample = new CellFootprints();
                traffic.Cells.Add(cell, sample);
                RecordCount++;
            }
            sample.Seconds += seconds;
            if (moving)
                sample.MovingSeconds += seconds;
            if (crossing)
                sample.Crossings++;
            var delta = new Totals(crossing ? 1 : 0, seconds, moving ? seconds : 0f);
            if (traffic.WorldTotals != null || colonyCells != null || individualCells != null)
            {
                int world = getWorld(cell);
                if (traffic.WorldTotals != null)
                {
                    traffic.WorldTotals.TryGetValue(world, out Totals total);
                    traffic.WorldTotals[world] = total.Add(delta);
                }
                if (colonyCells != null && colonyWorld == world)
                    AddCell(colonyCells, cell, delta);
                if (individualCells != null && individualId == id && individualWorld == world)
                    AddCell(individualCells, cell, delta);
            }
            Changed(id);
        }

        internal void Prune(int currentCycle, int window)
        {
            if (lastCycle == currentCycle && lastWindow == window)
                return;
            lastCycle = currentCycle;
            lastWindow = window;
            int firstCycle = currentCycle - window + 1;
            expiredDuplicants.Clear();
            foreach (KeyValuePair<int, DuplicantFootprintHistory> duplicant in duplicants)
            {
                expiredCycles.Clear();
                foreach (int cycle in duplicant.Value.Cycles.Keys)
                {
                    if (cycle < firstCycle || cycle > currentCycle)
                        expiredCycles.Add(cycle);
                }
                foreach (int cycle in expiredCycles)
                {
                    RecordCount -= duplicant.Value.Cycles[cycle].Cells.Count;
                    duplicant.Value.Cycles.Remove(cycle);
                }
                if (expiredCycles.Count > 0)
                {
                    InvalidateViewCells(duplicant.Key);
                    Changed(duplicant.Key);
                }
                if (duplicant.Value.Cycles.Count == 0)
                    expiredDuplicants.Add(duplicant.Key);
            }
            foreach (int id in expiredDuplicants)
            {
                duplicants.Remove(id);
                duplicantRevisions.Remove(id);
            }
        }

        internal void RemoveDuplicant(int id)
        {
            if (!duplicants.TryGetValue(id, out DuplicantFootprintHistory duplicant))
                return;
            foreach (CycleFootprints cycle in duplicant.Cycles.Values)
                RecordCount -= cycle.Cells.Count;
            duplicants.Remove(id);
            InvalidateViewCells(id);
            Changed(id);
            duplicantRevisions.Remove(id);
        }

        private void Changed(int id)
        {
            duplicantRevisions[id] = ++Revision;
            colonyCache = null;
            if (individualCache != null && individualCache.DuplicantId == id)
                individualCache = null;
        }

        private static void AddCell(Dictionary<int, Totals> cells, int cell, Totals delta)
        {
            cells.TryGetValue(cell, out Totals total);
            cells[cell] = total.Add(delta);
        }

        private void InvalidateViewCells(int id)
        {
            colonyCells = null;
            if (individualId == id)
                individualCells = null;
        }

        internal void ReleaseViewCaches()
        {
            colonyCells = null;
            individualCells = null;
            colonyCache = null;
            individualCache = null;
        }

        internal void InvalidateWorlds()
        {
            ReleaseViewCaches();
            foreach (DuplicantFootprintHistory duplicant in duplicants.Values)
            {
                foreach (CycleFootprints cycle in duplicant.Cycles.Values)
                    cycle.WorldTotals = null;
            }
            Revision++;
        }

        internal Snapshot GetSnapshot(int? id, int world)
        {
            long revision = Revision;
            if (id.HasValue)
                duplicantRevisions.TryGetValue(id.Value, out revision);
            Snapshot cached = id.HasValue ? individualCache : colonyCache;
            if (cached != null && cached.DuplicantId == id &&
                cached.WorldId == world && cached.Revision == revision)
                return cached;

            Dictionary<int, Totals> cells;
            if (id.HasValue)
            {
                if (individualCells == null || individualId != id.Value || individualWorld != world)
                {
                    individualCells = new Dictionary<int, Totals>(individualWorld == world ? individualCapacity : 0);
                    individualId = id.Value;
                    individualWorld = world;
                    if (duplicants.TryGetValue(id.Value, out DuplicantFootprintHistory duplicant))
                        Collect(duplicant, world, individualCells);
                }
                cells = individualCells;
            }
            else
            {
                if (colonyCells == null || colonyWorld != world)
                {
                    colonyCells = new Dictionary<int, Totals>(colonyWorld == world ? colonyCapacity : 0);
                    colonyWorld = world;
                    foreach (DuplicantFootprintHistory duplicant in duplicants.Values)
                        Collect(duplicant, world, colonyCells);
                }
                cells = colonyCells;
            }
            // Only detached copies are published; recording updates the private view aggregates.
            var snapshot = new Snapshot(new Dictionary<int, Totals>(cells), revision, id, world);
            if (id.HasValue)
            {
                individualCapacity = cells.Count;
                individualCache = snapshot;
            }
            else
            {
                colonyCapacity = cells.Count;
                colonyCache = snapshot;
            }
            return snapshot;
        }

        internal Totals GetSummary(int id, int world)
        {
            Totals total = default;
            if (duplicants.TryGetValue(id, out DuplicantFootprintHistory duplicant))
            {
                foreach (CycleFootprints cycle in duplicant.Cycles.Values)
                {
                    if (cycle.WorldTotals == null)
                    {
                        cycle.WorldTotals = new Dictionary<int, Totals>();
                        foreach (KeyValuePair<int, CellFootprints> cell in cycle.Cells)
                        {
                            int cellWorld = getWorld(cell.Key);
                            cycle.WorldTotals.TryGetValue(cellWorld, out Totals subtotal);
                            cycle.WorldTotals[cellWorld] = subtotal.Add(Totals.From(cell.Value));
                        }
                    }
                    if (cycle.WorldTotals.TryGetValue(world, out Totals summary))
                        total = total.Add(summary);
                }
            }
            return total;
        }

        private void Collect(DuplicantFootprintHistory duplicant, int world, Dictionary<int, Totals> cells)
        {
            foreach (CycleFootprints cycle in duplicant.Cycles.Values)
            {
                foreach (KeyValuePair<int, CellFootprints> entry in cycle.Cells)
                {
                    if (getWorld(entry.Key) != world)
                        continue;
                    cells.TryGetValue(entry.Key, out Totals total);
                    cells[entry.Key] = total.Add(Totals.From(entry.Value));
                }
            }
        }
    }
}
