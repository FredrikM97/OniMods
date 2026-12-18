global using UnityEngine;
global using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

public interface ISaveLoadable { }

public interface ISim200ms
{
    void Sim200ms(float dt);
}

public interface ISim1000ms
{
    void Sim1000ms(float dt);
}

public sealed class GameClock
{
    public static GameClock Instance { get; set; } = new GameClock();
    public int Cycle { get; set; }
    public int GetCycle() => Cycle;
}

public sealed class KPrefabID
{
    public int InstanceID { get; set; }
    public bool Dead { get; set; }
    public bool HasTag(object tag) => Dead;
}

public sealed class MinionIdentity : KMonoBehaviour, IAssignableIdentity
{
    public string Name = "";
    public string GetProperName() => Name;
}

public sealed class Navigator
{
    public bool Moving { get; set; }
    public bool IsMoving() => Moving;
}

public static class GameTags
{
    public static object Dead { get; } = new();
}

public enum GameHashes
{
    Died,
    RefreshUserMenu
}

public sealed class Game
{
    public static Game Instance { get; } = new();
    public UserMenu userMenu { get; } = new();
}

public sealed class UserMenu
{
    public void AddButton(object gameObject, KIconButtonMenu.ButtonInfo button) { }
}

public static class KIconButtonMenu
{
    public sealed class ButtonInfo
    {
        public ButtonInfo(string iconName, string text, Action on_click, string tooltipText) { }
    }
}

public static class Grid
{
    public static byte[] WorldIdx { get; } = new byte[100];
    public static readonly Dictionary<GameObject, int> Cells = new();
    public static bool IsValidCell(int cell) => cell >= 0 && cell < WorldIdx.Length;
    public static int PosToCell(KMonoBehaviour behaviour) => Cells.GetValueOrDefault(behaviour.gameObject);
}

namespace KSerialization
{
    public enum MemberSerialization { OptIn }

    public sealed class SerializationConfigAttribute : Attribute
    {
        public SerializationConfigAttribute(MemberSerialization value) { }
    }

    public sealed class SerializeAttribute : Attribute { }
}

namespace DuplicantFootprints
{
    internal static class FootprintsOptions
    {
        internal static int Cycles { get; set; } = 5;
    }

    // The real overlay derives from the game's OverlayModes.Mode; this keeps what the mod reads.
    internal sealed class Overlay
    {
        internal static Overlay Instance { get; set; }
        internal static void Reset() => Instance = null;
        internal bool Individual, TimeSpent, SharedScale;
        internal void Invalidate() { }
        internal void Inspect(MinionIdentity identity) { }
    }
}
