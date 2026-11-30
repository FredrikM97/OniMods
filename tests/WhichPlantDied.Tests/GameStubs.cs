global using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string methodName) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class HarmonyPostfix : Attribute { }
}

namespace UnityEngine
{
    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }
    }

    public sealed class Transform
    {
        public Vector3 position;
    }

    public static class Debug
    {
        public static readonly List<string> Warnings = new();
        public static void LogWarning(object message) => Warnings.Add(message.ToString());
    }
}

public sealed class StandardCropPlant
{
    public int Cell;
    public UnityEngine.Transform transform = new();
    public Notification CreateDeathNotification() => new();
}

public sealed class Notification
{
    public delegate void ClickCallback(object data);
    public readonly string titleText;
    public ClickCallback customClickCallback;
    public object customClickData;

    public Notification(string title = "Plant died") => titleText = title;
}

public static class Grid
{
    public static readonly byte[] WorldIdx = new byte[100];
    public static int PosToCell(StandardCropPlant plant) => plant.Cell;
    public static bool IsValidCell(int cell) => cell >= 0 && cell < WorldIdx.Length;
}

public sealed class CameraController
{
    public static CameraController Instance;
    public int? WorldId;
    public UnityEngine.Vector3 Position;
    public float OrthographicSize = 10f;
    public int WorldSwitches;
    public int Pans;

    public void ActiveWorldStarWipe(int worldId, UnityEngine.Vector3 position, float forceOrthgraphicSize = 10f)
    {
        WorldSwitches++;
        WorldId = worldId;
        Position = position;
        OrthographicSize = forceOrthgraphicSize;
        ClusterManager.Instance.activeWorldId = worldId;
    }

    public void CameraGoTo(UnityEngine.Vector3 position)
    {
        Pans++;
        WorldId = ClusterManager.Instance.activeWorldId;
        Position = position;
    }
}

public sealed class ClusterManager
{
    public static ClusterManager Instance;
    public int activeWorldId = 1;
    public readonly Dictionary<int, object> Worlds = new();
    public object GetWorld(int worldId) => Worlds.TryGetValue(worldId, out var world) ? world : null;
}
