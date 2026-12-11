using TransitTubeOverlay;
using Xunit;

public sealed class TransitTubeFilterSelectionTests
{
    [Fact]
    public void AddFilterPreservesExistingFiltersAndDoesNotAddDuplicates()
    {
        ToolParameterMenu.ToggleData[] filters =
        {
            new("BUILDINGS", ToolParameterMenu.ToggleState.Off)
        };

        TransitTubeFilterSelection.AddFilter(ref filters);
        TransitTubeFilterSelection.AddFilter(ref filters);

        Assert.Equal(2, filters.Length);
        Assert.Equal("BUILDINGS", filters[0].name);
        Assert.Equal("TRAVELTUBES", filters[1].name);
        Assert.Equal(ToolParameterMenu.ToggleState.Off, filters[1].state);
    }

    [Fact]
    public void SelectEnablesOnlyTheTransitTubeFilter()
    {
        ToolParameterMenu.ToggleData[] filters =
        {
            new("BUILDINGS", ToolParameterMenu.ToggleState.Off),
            new("TRAVELTUBES", ToolParameterMenu.ToggleState.Off),
            new("LOGIC", ToolParameterMenu.ToggleState.Off)
        };

        TransitTubeFilterSelection.Select(filters, "TRAVELTUBES");

        Assert.Equal(ToolParameterMenu.ToggleState.Disabled, filters[0].state);
        Assert.Equal(ToolParameterMenu.ToggleState.On, filters[1].state);
        Assert.Equal(ToolParameterMenu.ToggleState.Disabled, filters[2].state);
    }

    [Fact]
    public void SelectFailsIfTransitTubeFilterIsMissing()
    {
        ToolParameterMenu.ToggleData[] filters =
        {
            new("BUILDINGS", ToolParameterMenu.ToggleState.Off)
        };

        Assert.Throws<InvalidOperationException>(
            () => TransitTubeFilterSelection.Select(filters, "TRAVELTUBES"));
        Assert.Equal(ToolParameterMenu.ToggleState.Off, filters[0].state);
    }
}
