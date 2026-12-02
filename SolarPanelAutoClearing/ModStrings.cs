namespace SolarPanelAutoClearing
{
    public static class ModStrings
    {
        public static class MENU
        {
            public static LocString ENABLE = "Enable Auto Clearing";
            public static LocString DISABLE = "Disable Auto Clearing";
            public static LocString ENABLE_TOOLTIP = "Mark all diggable natural tiles in this solar panel's clearing area for digging, including existing tiles.";
            public static LocString DISABLE_TOOLTIP = "Stop marking natural tiles around this solar panel for digging. Existing dig orders remain.";
        }

        public static class STATUS
        {
            public static LocString NAME = "Auto Clearing: {State}";
            public static LocString TOOLTIP = "{State}. All diggable natural tiles in the highlighted area are marked for digging. Built tiles and existing dig orders are left alone.";
            public static LocString ENABLED = "Enabled";
            public static LocString DISABLED = "Disabled";
        }
    }
}
