namespace SolarPanelAutoClearing
{
    public static class ModStrings
    {
        public static class MENU
        {
            public static LocString ENABLE = "Enable Auto Clearing";
            public static LocString DISABLE = "Disable Auto Clearing";
            public static LocString ENABLE_TOOLTIP = "Mark newly formed natural tiles around this solar panel for digging.";
            public static LocString DISABLE_TOOLTIP = "Stop marking newly formed natural tiles around this solar panel.";
        }

        public static class STATUS
        {
            public static LocString NAME = "Auto Clearing: {State}";
            public static LocString TOOLTIP = "{State}. The highlighted area shows this panel's clearing range. Existing tiles and dig orders are left alone.";
            public static LocString ENABLED = "Enabled";
            public static LocString DISABLED = "Disabled";
        }
    }
}
