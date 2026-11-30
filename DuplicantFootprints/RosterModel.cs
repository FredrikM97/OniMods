using System;
using System.Collections.Generic;

namespace DuplicantFootprints
{
    internal enum RosterSort
    {
        Name,
        MovingTime,
        Crossings
    }

    internal sealed class RosterEntry
    {
        internal int Id;
        internal string Name;
        internal string WorldName;
        internal int WorldId;
        internal Totals Totals;
    }

    internal sealed class RosterModel
    {
        internal const int PageSize = 25;
        private readonly List<RosterEntry> entries = new List<RosterEntry>();

        internal List<RosterEntry> Filtered { get; } = new List<RosterEntry>();
        internal RosterEntry Selected { get; private set; }
        internal string Search { get; set; } = "";
        internal int? WorldFilter { get; set; }
        internal RosterSort Sort { get; set; }
        internal int Page { get; set; }
        internal int PageCount => Math.Max(1, (Filtered.Count + PageSize - 1) / PageSize);

        internal IEnumerable<RosterEntry> GetPage()
        {
            int end = Math.Min(Filtered.Count, (Page + 1) * PageSize);
            for (int i = Page * PageSize; i < end; i++)
                yield return Filtered[i];
        }

        internal void Refresh(IEnumerable<RosterEntry> source)
        {
            entries.Clear();
            entries.AddRange(source);
            if (Selected != null)
            {
                RosterEntry updated = entries.Find(entry => entry.Id == Selected.Id);
                if (updated != null)
                    Selected = updated;
            }
            Filter();
        }

        internal void Filter()
        {
            Filtered.Clear();
            foreach (RosterEntry entry in entries)
            {
                if (WorldFilter.HasValue && entry.WorldId != WorldFilter.Value)
                    continue;
                if (Search.Length > 0 &&
                    entry.Name.IndexOf(Search, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    entry.WorldName.IndexOf(Search, StringComparison.CurrentCultureIgnoreCase) < 0)
                    continue;
                Filtered.Add(entry);
            }
            Filtered.Sort(Compare);
            Page = Math.Min(Math.Max(Page, 0), PageCount - 1);
        }

        internal void Select(RosterEntry entry)
        {
            Selected = entry;
            int index = Filtered.FindIndex(candidate => candidate.Id == entry.Id);
            if (index >= 0)
                Page = index / PageSize;
        }

        internal void Move(int direction)
        {
            if (Filtered.Count == 0)
                return;
            int index = Selected == null ? -1 : Filtered.FindIndex(entry => entry.Id == Selected.Id);
            index = index < 0 ? (direction > 0 ? 0 : Filtered.Count - 1) :
                (index + direction + Filtered.Count) % Filtered.Count;
            Select(Filtered[index]);
        }

        private int Compare(RosterEntry left, RosterEntry right)
        {
            int comparison = 0;
            if (Sort == RosterSort.MovingTime)
            {
                float leftValue = left.Totals.Seconds > 0f ? left.Totals.MovingPercent : -1f;
                float rightValue = right.Totals.Seconds > 0f ? right.Totals.MovingPercent : -1f;
                comparison = rightValue.CompareTo(leftValue);
            }
            else if (Sort == RosterSort.Crossings)
                comparison = right.Totals.Crossings.CompareTo(left.Totals.Crossings);
            if (comparison == 0)
                comparison = StringComparer.CurrentCultureIgnoreCase.Compare(left.Name, right.Name);
            if (comparison == 0)
                comparison = StringComparer.CurrentCultureIgnoreCase.Compare(left.WorldName, right.WorldName);
            return comparison != 0 ? comparison : left.Id.CompareTo(right.Id);
        }
    }
}
