using System;

namespace TransitTubeOverlay
{
    internal static class TransitTubeFilterSelection
    {
        public static void AddFilter(ref ToolParameterMenu.ToggleData[] filters)
        {
            if (filters == null)
                return;

            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].name == CONSTANTS.FILTERLAYERS.TRAVELTUBE)
                    return;
            }

            Array.Resize(ref filters, filters.Length + 1);
            filters[filters.Length - 1] = new ToolParameterMenu.ToggleData(
                CONSTANTS.FILTERLAYERS.TRAVELTUBE,
                ToolParameterMenu.ToggleState.Off);
        }

        public static void Select(
            ToolParameterMenu.ToggleData[] filters,
            string selectedFilter)
        {
            if (filters == null)
                throw new ArgumentNullException(nameof(filters));
            if (string.IsNullOrEmpty(selectedFilter))
                throw new ArgumentException("A filter name is required.", nameof(selectedFilter));

            int selectedIndex = -1;
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].name != selectedFilter)
                    continue;
                if (selectedIndex >= 0)
                    throw new InvalidOperationException($"Filter '{selectedFilter}' appears more than once.");

                selectedIndex = i;
            }

            if (selectedIndex < 0)
                throw new InvalidOperationException($"Filter '{selectedFilter}' was not added to the menu.");

            for (int i = 0; i < filters.Length; i++)
            {
                filters[i].state = i == selectedIndex
                    ? ToolParameterMenu.ToggleState.On
                    : ToolParameterMenu.ToggleState.Disabled;
            }
        }
    }
}
