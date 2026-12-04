namespace BuildingAutoClearing
{
    public static class ModStrings
    {
        public static class MENU
        {
            public static LocString ENABLE = "Enable Building Auto Clearing";
            public static LocString DISABLE = "Disable Building Auto Clearing";
            public static LocString ENABLE_TOOLTIP = "Automatically mark diggable natural tiles occupying this building's cells for digging, including existing tiles. Uses the building's priority.";
            public static LocString DISABLE_TOOLTIP = "Stop marking natural tiles inside this building for digging. Existing dig orders remain.";
        }

        public static class STATUS
        {
            public static LocString NAME = "Building Auto Clearing: {State}";
            public static LocString TOOLTIP = "{State}. Diggable natural tiles in this building's occupied cells are marked for digging. Surrounding cells, built tiles, and existing dig orders are left alone.";
            public static LocString ENABLED = "Enabled";
            public static LocString DISABLED = "Disabled";
        }
    }
}
