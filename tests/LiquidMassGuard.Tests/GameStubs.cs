global using Xunit;

namespace UnityEngine
{
    public struct Vector3 { }

    public static class Time
    {
        public static float unscaledTime;
    }
}

public abstract class KMonoBehaviour { }
public interface ISim1000ms { void Sim1000ms(float dt); }
public enum NotificationType { Bad }
public enum SimHashes { Water }

public sealed class Element
{
    public bool IsLiquid;
    public SimHashes id;
}

public static class ElementLoader
{
    public static List<Element> elements = new();
}

public static class Grid
{
    public static float[] Mass = Array.Empty<float>();
    public static Element[] Element = Array.Empty<Element>();
    public static ushort[] ElementIdx = Array.Empty<ushort>();
    public static byte[] WorldIdx = Array.Empty<byte>();
    public static int CellCount => Mass.Length;

    public static UnityEngine.Vector3 CellToPos(int cell) => default;
    public static int CellLeft(int cell) => cell - 1;
    public static int CellRight(int cell) => cell + 1;
    public static int CellAbove(int cell) => cell + 2;
    public static int CellBelow(int cell) => cell - 2;
    public static bool IsValidCellInWorld(int cell, byte world) =>
        IsValidCell(cell) && WorldIdx[cell] == world;
    private static bool IsValidCell(int cell) => (uint)cell < (uint)CellCount;
}

public sealed class GameClock
{
    public static GameClock Instance = new();
    public double Time;
    public double GetTimeAsDouble() => Time;
}

public sealed class SpeedControlScreen
{
    public static SpeedControlScreen Instance;
    public bool IsPaused;
}

public static class SimMessages
{
    public static readonly List<int> ConsumedCells = new();
    public static void ConsumeMass(int cell, SimHashes element, float mass, int disease) =>
        ConsumedCells.Add(cell);
}

public sealed class Notification
{
    private readonly Func<List<Notification>, object, string> tooltip;
    public readonly string Title;
    public readonly Action<object> Click;

    public Notification(string title, NotificationType type,
        Func<List<Notification>, object, string> tooltip, bool expires,
        Action<object> custom_click_callback, bool show_dismiss_button)
    {
        Title = title;
        this.tooltip = tooltip;
        Click = custom_click_callback;
    }

    public string ResolveTooltip() => tooltip(new List<Notification>(), null);
}

public sealed class NotificationManager
{
    public static NotificationManager Instance = new();
    public readonly List<Notification> Notifications = new();
    public void AddNotification(Notification notification) => Notifications.Add(notification);
}

public static class Debug
{
    public static readonly List<string> Warnings = new();
    public static readonly List<string> Errors = new();
    public static void LogWarning(object message) => Warnings.Add(message.ToString());
    public static void LogError(object message) => Errors.Add(message.ToString());
}

public sealed class CameraController
{
    public static CameraController Instance;
    public float OrthographicSize;
    public void CameraGoTo(UnityEngine.Vector3 position) { }
    public void ActiveWorldStarWipe(int world, UnityEngine.Vector3 position, float size) { }
}

public sealed class ClusterManager
{
    public static ClusterManager Instance;
    public int activeWorldId;
    public object GetWorld(int world) => new object();
}

namespace LiquidMassGuard
{
    internal static class LiquidGuardOptions
    {
        internal static bool DryRun;
    }
}
