using DuplicantFootprints;

public sealed class RosterTests
{
    [Fact]
    public void FiltersAcrossWorldsAndMovesThroughMatches()
    {
        var ada = Entry(1, "Ada", "Terra");
        var model = new RosterModel();
        model.Refresh(new[] { Entry(2, "Meep", "Frozen"), ada });
        Assert.Equal(1, model.Selected.Id);
        model.Search = "fRoZeN";
        model.Filter();
        Assert.Equal(2, Assert.Single(model.Filtered).Id);
        Assert.Equal(2, model.Selected.Id);

        model.Move(1);
        Assert.Equal(2, model.Selected.Id);
        model.Move(1);
        Assert.Equal(2, model.Selected.Id);

        model.Refresh(new[] { Entry(2, "Meep", "Frozen") });
        Assert.Equal(2, model.Selected.Id);
        model.Refresh(Array.Empty<RosterEntry>());
        Assert.Null(model.Selected);
    }

    [Fact]
    public void StepsAcrossTheFilteredOrderAndWrapsAtBothEnds()
    {
        var entries = new List<RosterEntry>();
        for (int i = 0; i < 1000; i++)
            entries.Add(Entry(i, "Dupe " + i.ToString("D4"), "Terra"));
        var model = new RosterModel();
        model.Refresh(entries);
        model.Select(entries[24]);

        model.Move(1);

        Assert.Equal(25, model.Selected.Id);
        var seen = new HashSet<int>();
        for (int i = 0; i < entries.Count; i++)
        {
            Assert.True(seen.Add(model.Selected.Id));
            model.Move(1);
        }
        Assert.Equal(1000, seen.Count);
        Assert.Equal(25, model.Selected.Id);

        model.Select(entries[999]);
        model.Move(1);
        Assert.Equal(0, model.Selected.Id);
        model.Move(-1);
        Assert.Equal(999, model.Selected.Id);
    }

    [Fact]
    public void SortsMetricsDescendingWithStableNameAndIdTiesAndNoDataLast()
    {
        var model = new RosterModel();
        RosterEntry noData = Entry(1, "Ada", "Terra");
        RosterEntry low = Entry(2, "Meep", "Terra");
        RosterEntry high = Entry(3, "Zoe", "Terra");
        low.Totals = new Totals(50, 100f, 20f);
        high.Totals = new Totals(10, 100f, 80f);
        model.Sort = RosterSort.MovingTime;
        model.Refresh(new[] { noData, low, high });
        Assert.Equal(new[] { 3, 2, 1 }, model.Filtered.Select(entry => entry.Id));

        model.Sort = RosterSort.Crossings;
        model.Filter();
        Assert.Equal(new[] { 2, 3, 1 }, model.Filtered.Select(entry => entry.Id));
        model.Sort = RosterSort.Name;
        model.Refresh(new[] { Entry(9, "Ada", "Terra"), Entry(8, "Ada", "Terra") });
        Assert.Equal(new[] { 8, 9 }, model.Filtered.Select(entry => entry.Id));
    }

    private static RosterEntry Entry(int id, string name, string world)
    {
        return new RosterEntry { Id = id, Name = name, WorldName = world };
    }
}
