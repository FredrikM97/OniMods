public sealed class TravelTube
{
}

public static class ToolParameterMenu
{
    public enum ToggleState
    {
        Off,
        On,
        Disabled
    }

    public struct ToggleData
    {
        public string name;
        public ToggleState state;

        public ToggleData(string name, ToggleState state)
        {
            this.name = name;
            this.state = state;
        }
    }
}
