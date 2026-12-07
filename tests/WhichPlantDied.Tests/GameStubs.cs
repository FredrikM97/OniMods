global using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type type, string methodName) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class HarmonyPostfix : Attribute { }

    public static class AccessTools
    {
        public static System.Reflection.MethodInfo DeclaredMethod(Type type, string name) =>
            type.GetMethod(name, System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
    }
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

    public sealed class GameObject
    {
        private readonly Dictionary<Type, object> components = new();
        public readonly Transform transform = new();
        public int Cell;

        public T GetComponent<T>() where T : class =>
            components.TryGetValue(typeof(T), out var component) ? (T)component : null;

        public T AddOrGet<T>() where T : KMonoBehaviour, new()
        {
            T component = GetComponent<T>();
            if (component == null)
            {
                component = new T { gameObject = this };
                components.Add(typeof(T), component);
            }
            return component;
        }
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

public sealed class CritterTrapPlant
{
    public int Cell;
    public UnityEngine.Transform transform = new();
    public Notification CreateDeathNotification() => new();
}

public static class StateMachine
{
    public class Instance
    {
        public int Cell;
        public UnityEngine.Transform transform = new();
    }
}

public static class SpaceTreePlant
{
    public static Notification CreateDeathNotification(StateMachine.Instance smi) => new();
}

public static class SeaTreeRoot
{
    public static Notification CreateDeathNotification(StateMachine.Instance smi) => new();
}

public static class SeaTreeBranch
{
    private static Notification CreateDeathNotification(StateMachine.Instance smi) => new();
}

public static class VineMother
{
    public static Notification CreateDeathNotification(StateMachine.Instance smi) => new();
}

public static class VineBranch
{
    private static Notification CreateDeathNotification(StateMachine.Instance smi) => new();
}

public class KMonoBehaviour
{
    private readonly Dictionary<int, Action<object>> handlers = new();
    public UnityEngine.GameObject gameObject;
    public UnityEngine.Transform transform => gameObject.transform;
    public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    protected virtual void OnPrefabInit() { }
    public void Initialize() => OnPrefabInit();
    public void Subscribe(int hash, Action<object> handler) => handlers[hash] = handler;
    public void Trigger(int hash) => handlers[hash](null);
}

public static class Assets
{
    public static void AddPrefab(KPrefabID prefab) { }
}

public enum GameHashes { Died }
public static class GameTags
{
    public const string Plant = "Plant";
    public const string Uprooted = "Uprooted";
}

public sealed class KPrefabID : KMonoBehaviour
{
    public readonly HashSet<string> Tags = new();
    public bool HasTag(string tag) => Tags.Contains(tag);
}

public sealed class ReceptacleMonitor : KMonoBehaviour
{
    public bool Replanted;
}

public sealed class Notifier : KMonoBehaviour
{
    public readonly List<Notification> Notifications = new();
    public void Add(Notification notification, string suffix = "")
    {
        WhichPlantDied.ExistingPlantNotificationPatch.Prefix(notification, out bool isPlantDeath);
        notification.Notifier = this;
        Notifications.Add(notification);
        WhichPlantDied.ExistingPlantNotificationPatch.Postfix(this, notification, isPlantDeath);
    }
}

public enum NotificationType { Bad }

public static class STRINGS
{
    public static class CREATURES
    {
        public static class STATUSITEMS
        {
            public static class PLANTDEATH
            {
                public const string NOTIFICATION = "Plants have died";
                public const string NOTIFICATION_TOOLTIP = "Plants died:";
            }
        }
    }
}

public static class GameExtensions
{
    public static string GetProperName(this UnityEngine.GameObject gameObject) => "Decorative plant";
    public static string ReduceMessages(this List<Notification> notifications, bool countNames) => "";
}

public sealed class Notification
{
    public delegate void ClickCallback(object data);
    public readonly string titleText;
    public ClickCallback customClickCallback;
    public object customClickData;
    public Notifier Notifier;

    public Notification(string title = "Plant died") => titleText = title;
    public Notification(string title, NotificationType type, Func<List<Notification>, object, string> tooltip,
        object tooltipData) => titleText = title;
}

public static class Grid
{
    public static readonly byte[] WorldIdx = new byte[100];
    public static int PosToCell(StandardCropPlant plant) => plant.Cell;
    public static int PosToCell(CritterTrapPlant plant) => plant.Cell;
    public static int PosToCell(StateMachine.Instance plant) => plant.Cell;
    public static int PosToCell(KMonoBehaviour plant) => plant.gameObject.Cell;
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
