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
            if (traffic.WorldTotals != null)
            {
                int world = getWorld(cell);
                traffic.WorldTotals.TryGetValue(world, out Totals total);
                traffic.WorldTotals[world] = total.Add(
                    new Totals(crossing ? 1 : 0, seconds, moving ? seconds : 0f));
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
                    Changed(duplicant.Key);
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

        internal Snapshot GetSnapshot(int? id, int world)
        {
            long revision = Revision;
            if (id.HasValue)
                duplicantRevisions.TryGetValue(id.Value, out revision);
            Snapshot cached = id.HasValue ? individualCache : colonyCache;
            if (cached != null && cached.DuplicantId == id &&
                cached.WorldId == world && cached.Revision == revision)
                return cached;

            var cells = new Dictionary<int, Totals>();
            if (id.HasValue)
            {
                if (duplicants.TryGetValue(id.Value, out DuplicantFootprintHistory duplicant))
                    Collect(duplicant, world, cells);
            }
            else
            {
                foreach (DuplicantFootprintHistory duplicant in duplicants.Values)
                    Collect(duplicant, world, cells);
            }
            var snapshot = new Snapshot(cells, revision, id, world);
            if (id.HasValue)
                individualCache = snapshot;
            else
                colonyCache = snapshot;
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
