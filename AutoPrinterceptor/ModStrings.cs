namespace AutoPrinterceptor
{
    public static class ModStrings
    {
        public static class MENU
        {
            public static LocString ENABLE = "Enable Auto Intercept";
            public static LocString DISABLE = "Disable Auto Intercept";
            public static LocString ENABLE_TOOLTIP = "Automatically intercept Printing Pod charges, consuming their normal choices.";
            public static LocString DISABLE_TOOLTIP = "Stop automatically intercepting Printing Pod charges.";
        }

        public static class STATUS
        {
            public static LocString NAME = "Auto Intercept: {State}";
            public static LocString TOOLTIP = "{State}. Automatic interception consumes the Printing Pod's normal choices.";
            public static LocString INITIALIZING = "Initializing";
            public static LocString DISABLED = "Disabled";
            public static LocString LOCKED = "Printerceptor locked";
            public static LocString INOPERATIONAL = "Printerceptor not operational";
            public static LocString FULL = "Charge storage full";
            public static LocString CHOOSING = "Paused while Printing Pod choices are open";
            public static LocString WAITING = "Waiting for a Printing Pod charge";
            public static LocString READY = "Ready to intercept";
        }
    }
}
