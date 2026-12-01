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
        internal Totals Totals;
    }

    internal sealed class RosterModel
    {
        private readonly List<RosterEntry> entries = new List<RosterEntry>();

        internal List<RosterEntry> Filtered { get; } = new List<RosterEntry>();
        internal RosterEntry Selected { get; private set; }
        internal string Search { get; set; } = "";
        internal RosterSort Sort { get; set; }

        internal void Refresh(IEnumerable<RosterEntry> source)
        {
            entries.Clear();
            entries.AddRange(source);
            if (Selected != null)
                Selected = entries.Find(entry => entry.Id == Selected.Id);
            Filter();
        }

        internal void Filter()
        {
            Filtered.Clear();
            foreach (RosterEntry entry in entries)
            {
                if (Search.Length > 0 &&
                    entry.Name.IndexOf(Search, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    entry.WorldName.IndexOf(Search, StringComparison.CurrentCultureIgnoreCase) < 0)
                    continue;
                Filtered.Add(entry);
            }
            Filtered.Sort(Compare);
            if (Selected == null || !Filtered.Exists(entry => entry.Id == Selected.Id))
                Selected = Filtered.Count > 0 ? Filtered[0] : null;
        }

        internal void Select(RosterEntry entry)
        {
            Selected = entry;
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
