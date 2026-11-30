using DuplicantFootprints;

public sealed class RosterTests
{
    [Fact]
    public void KeepsIndividualPinnedWhenSearchWorldOrRosterMembershipChanges()
    {
        var ada = Entry(1, "Ada", "Terra", 0);
        var model = new RosterModel();
        model.Refresh(new[] { ada, Entry(2, "Meep", "Frozen", 1) });
        model.Select(ada);
        model.Search = "fRoZeN";
        model.Filter();
        Assert.Equal(2, Assert.Single(model.Filtered).Id);
        Assert.Same(ada, model.Selected);

        model.WorldFilter = 0;
        model.Filter();
        Assert.Empty(model.Filtered);
        model.Move(1);
        Assert.Same(ada, model.Selected);
        model.Refresh(Array.Empty<RosterEntry>());
        Assert.Same(ada, model.Selected);
    }

    [Fact]
    public void StepsAcrossPagesAndWrapsWithinTheFilteredOrder()
    {
        var entries = new List<RosterEntry>();
        for (int i = 0; i < 1000; i++)
            entries.Add(Entry(i, "Dupe " + i.ToString("D4"), "Terra", 0));
        var model = new RosterModel();
        model.Refresh(entries);
        model.Select(entries[24]);

        model.Move(1);

        Assert.Equal(25, model.Selected.Id);
        Assert.Equal(1, model.Page);
        Assert.Contains(model.Selected, model.GetPage());
        var seen = new HashSet<int>();
        for (int page = 0; page < model.PageCount; page++)
        {
            model.Page = page;
            RosterEntry[] visible = model.GetPage().ToArray();
            Assert.InRange(visible.Length, 1, 25);
            foreach (RosterEntry entry in visible)
                Assert.True(seen.Add(entry.Id));
        }
        Assert.Equal(1000, seen.Count);
        model.Select(entries[999]);
        model.Move(1);
        Assert.Equal(0, model.Selected.Id);
        Assert.Equal(0, model.Page);
        model.Move(-1);
        Assert.Equal(999, model.Selected.Id);
    }

    [Fact]
    public void SortsMetricsDescendingWithStableNameAndIdTiesAndNoDataLast()
    {
        var model = new RosterModel();
        RosterEntry noData = Entry(1, "Ada", "Terra", 0);
        RosterEntry low = Entry(2, "Meep", "Terra", 0);
        RosterEntry high = Entry(3, "Zoe", "Terra", 0);
        low.Totals = new Totals(50, 100f, 20f);
        high.Totals = new Totals(10, 100f, 80f);
        model.Sort = RosterSort.MovingTime;
        model.Refresh(new[] { noData, low, high });
        Assert.Equal(new[] { 3, 2, 1 }, model.Filtered.Select(entry => entry.Id));

        model.Sort = RosterSort.Crossings;
        model.Filter();
        Assert.Equal(new[] { 2, 3, 1 }, model.Filtered.Select(entry => entry.Id));
        model.Sort = RosterSort.Name;
        model.Refresh(new[] { Entry(9, "Ada", "Terra", 0), Entry(8, "Ada", "Terra", 0) });
        Assert.Equal(new[] { 8, 9 }, model.Filtered.Select(entry => entry.Id));
    }

    private static RosterEntry Entry(int id, string name, string world, int worldId)
    {
        return new RosterEntry { Id = id, Name = name, WorldName = world, WorldId = worldId };
    }
}
