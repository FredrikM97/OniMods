namespace NoMoreDispenserLoops
{
    internal static class DispenserOptions
    {
        internal static bool PreventConveyorLoops;
        internal static bool SeparateDispenserPriority;
    }
}

public enum ConduitType { Solid }
public interface IUtilityNetworkMgr
{
    object GetNetworkForCell(int cell);
}
public sealed class SolidConduitFlow
{
    public IUtilityNetworkMgr networkMgr = new TestConveyorNetworks();
}
public sealed class TestConveyorNetworks : IUtilityNetworkMgr
{
    public readonly Dictionary<int, FlowUtilityNetwork> Networks = new();
    public object GetNetworkForCell(int cell) => Networks.GetValueOrDefault(cell);
}
public sealed class FlowUtilityNetwork
{
    public interface IItem
    {
        int Cell { get; }
        UnityEngine.GameObject GameObject { get; }
    }
    public sealed class Item : IItem
    {
        public int Cell { get; set; }
        public UnityEngine.GameObject GameObject { get; set; }
    }
    public readonly List<IItem> sinks = new();
}
public sealed class Building
{
    public int Input;
    public int Output;
    public int GetUtilityInputCell() => Input;
    public int GetUtilityOutputCell() => Output;
}
public sealed class SolidConduitInbox { }
public sealed class SolidConduitDropper { }
public sealed class SolidConduitBridge { }
public sealed class Filterable
{
    public int SelectedTag;
}
public sealed class ElementFilter
{
    public int FilteredCell;
    public bool HasSecondaryConduitType(ConduitType type) => true;
    public int GetFilteredCell() => FilteredCell;
}
