global using Xunit;
global using Object = UnityEngine.Object;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace UnityEngine
{
    public class Object
    {
        public virtual string name { get; set; } = "";

        public static void Destroy(Object target)
        {
            if (target is GameObject go)
                go.transform.SetParent(null, false);
        }

        // Unity compares its objects through this operator, so mod code can compare unrelated components.
        public static bool operator ==(Object left, Object right) => ReferenceEquals(left, right);
        public static bool operator !=(Object left, Object right) => !ReferenceEquals(left, right);
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => base.GetHashCode();
    }

    public sealed class GameObject : Object
    {
        private readonly Dictionary<Type, object> components = new Dictionary<Type, object>();
        private readonly List<object> ordered = new List<object>();

        public bool activeSelf = true;
        public readonly RectTransform transform;

        public GameObject(string name = "", params Type[] types)
        {
            this.name = name;
            transform = new RectTransform { gameObject = this };
            foreach (Type type in types)
                if (type != typeof(RectTransform))
                    Attach(type, Activator.CreateInstance(type));
        }

        public GameObject Parent
        {
            get => transform.parent?.gameObject;
            set => transform.SetParent(value?.transform, false);
        }

        public bool activeInHierarchy => activeSelf && (Parent == null || Parent.activeInHierarchy);

        public void SetActive(bool active) => activeSelf = active;

        [ThreadStatic]
        public static bool ForbidComponentAccess;

        public T AddComponent<T>() where T : class, new()
        {
            if (typeof(T) == typeof(RectTransform) || typeof(T) == typeof(Transform))
                return transform as T;
            var component = new T();
            Attach(typeof(T), component);
            return component;
        }

        public T AddOrGet<T>() where T : class, new()
        {
            if (components.TryGetValue(typeof(T), out object existing))
                return (T)existing;
            return AddComponent<T>();
        }

        public T GetComponent<T>() where T : class
        {
            if (ForbidComponentAccess)
                throw new InvalidOperationException("Unity component access from a pathfinding worker.");
            if (typeof(T) == typeof(RectTransform) || typeof(T) == typeof(Transform))
                return transform as T;
            if (components.TryGetValue(typeof(T), out object component))
                return component as T;
            return ordered.OfType<T>().FirstOrDefault();
        }

        public T[] GetComponents<T>() where T : class => ordered.OfType<T>().ToArray();

        public T GetComponentInChildren<T>() where T : class => GetComponentsInChildren<T>(false).FirstOrDefault();

        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class =>
            Descendants<T>(includeInactive).ToArray();

        private IEnumerable<T> Descendants<T>(bool includeInactive) where T : class
        {
            if (!includeInactive && !activeSelf)
                yield break;
            foreach (T component in ordered.OfType<T>())
                yield return component;
            foreach (Transform child in transform.Children)
                foreach (T component in child.gameObject.Descendants<T>(includeInactive))
                    yield return component;
        }

        public T GetSMI<T>() where T : class => GetComponent<T>();

        public void SetComponent<T>(T component) where T : class
        {
            if (components.TryGetValue(typeof(T), out object previous))
                ordered.Remove(previous);
            Attach(typeof(T), component);
        }

        // A component created with new keeps its own object, like the game's prefabs do.
        internal void Register(object component)
        {
            components[component.GetType()] = component;
            ordered.Add(component);
        }

        private void Attach(Type key, object component)
        {
            components[key] = component;
            ordered.Add(component);
            if (component is Component attached)
            {
                attached.gameObject = this;
                attached.OnAttached();
            }
        }
    }

    public class Component : Object
    {
        public GameObject gameObject;

        public override string name { get => gameObject?.name ?? ""; set => gameObject.name = value; }
        public RectTransform transform => gameObject.transform;

        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
        public T GetComponentInChildren<T>() where T : class => gameObject.GetComponentInChildren<T>();
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class =>
            gameObject.GetComponentsInChildren<T>(includeInactive);

        // Lets stubs build their child objects once they belong to a game object.
        internal virtual void OnAttached() { }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled => enabled && gameObject != null && gameObject.activeInHierarchy;
    }

    public class MonoBehaviour : Behaviour { }

    public abstract class KMonoBehaviour : MonoBehaviour
    {
        private readonly Dictionary<int, Action<object>> callbacks = new();

        protected KMonoBehaviour()
        {
            gameObject = new GameObject();
            gameObject.Register(this);
        }

        public T GetSMI<T>() where T : class => gameObject.GetSMI<T>();

        protected virtual void OnPrefabInit() { }
        protected virtual void OnSpawn() { }
        protected virtual void OnCleanUp() { }
        protected void Subscribe(int hash, Action<object> callback) => callbacks[hash] = callback;
        public void Trigger(int hash, object data = null) => callbacks[hash](data);

        public void TestPrefabInit() => OnPrefabInit();
        public void TestSpawn() => OnSpawn();
        public void TestCleanUp() => OnCleanUp();
    }

    public class Transform : Component, System.Collections.IEnumerable
    {
        internal readonly List<Transform> Children = new();
        public Transform parent { get; private set; }
        public Vector3 position;

        public void SetParent(Transform value, bool worldPositionStays)
        {
            parent?.Children.Remove(this);
            parent = value;
            parent?.Children.Add(this);
        }

        public void SetAsFirstSibling()
        {
            parent.Children.Remove(this);
            parent.Children.Insert(0, this);
        }

        public System.Collections.IEnumerator GetEnumerator() => Children.ToList().GetEnumerator();
    }

    public sealed class RectTransform : Transform
    {
        public Vector2 anchorMin, anchorMax = Vector2.one, pivot = new Vector2(0.5f, 0.5f);
        public Vector2 anchoredPosition, sizeDelta, offsetMin, offsetMax;
    }

    public record struct Vector2(float x, float y)
    {
        public static Vector2 zero => new(0, 0);
        public static Vector2 one => new(1, 1);
        public static Vector2 up => new(0, 1);
    }

    public record struct Vector3(float x, float y, float z);

    public record struct Vector4(float x, float y, float z, float w)
    {
        public static Vector4 zero => default;
    }

    public record struct Color(float r, float g, float b, float a = 1)
    {
        public static Color clear => new(0, 0, 0, 0);
        public static Color white => new(1, 1, 1, 1);
        public static Color black => new(0, 0, 0, 1);
    }

    public record struct Color32(byte r, byte g, byte b, byte a)
    {
        public static implicit operator Color(Color32 c) => new(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
    }

    public sealed class RectOffset
    {
        public int left, right, top, bottom;
        public RectOffset() { }
        public RectOffset(int left, int right, int top, int bottom)
        {
            this.left = left;
            this.right = right;
            this.top = top;
            this.bottom = bottom;
        }
    }

    public enum TextAnchor
    {
        UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight
    }

    public enum KeyCode { Escape }

    public static class Input
    {
        public static bool GetKeyDown(KeyCode key) => false;
    }

    public static class Time
    {
        public static float unscaledTime => 0;
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new();
    }

    public static class Debug
    {
        public static readonly List<string> Errors = new();
        public static readonly List<string> Warnings = new();
        public static void LogError(object message) => Errors.Add(message.ToString());
        public static void LogWarning(object message) => Warnings.Add(message.ToString());
    }
}

namespace PeterHan.PLib.Options
{
    public sealed class ConfigFileAttribute : Attribute
    {
        public ConfigFileAttribute(bool SharedConfigLocation = false) { }
    }

    public sealed class OptionAttribute : Attribute
    {
        public OptionAttribute(string title, string tooltip) { }
    }

    public interface IOptionsEntry { }

    public interface IOptions
    {
        IEnumerable<IOptionsEntry> CreateOptions();
        void OnOptionsChanged();
    }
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

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type type, string methodName) { }
    }

    public static class AccessTools
    {
        public static Type TypeByName(string name) =>
            throw new NotSupportedException("The stub harness does not install Harmony patches.");
        public static System.Reflection.MethodInfo Method(Type type, string name) =>
            type.GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
    }
}

namespace SuitNetworks
{
    public interface ISaveLoadable { }

    public sealed class SuitLocker : UnityEngine.KMonoBehaviour
    {
        public UnityEngine.GameObject GameObject { get { return gameObject; } }
        public bool Available { get; set; } = true;
        public bool CanDropOffSuit() => Available;
        public KPrefabID StoredOutfit { get; set; }
        public KPrefabID UsableOutfit { get; set; }
        public Equipment ReturnedEquipment { get; private set; }
        public KPrefabID GetStoredOutfit() => StoredOutfit;
        public KPrefabID GetPartiallyChargedOutfit() => UsableOutfit;
        public float SuitScore { get; set; } = 1f;
        public float GetSuitScore() => SuitScore;
        public void UnequipFrom(Equipment equipment) => ReturnedEquipment = equipment;

        public sealed class ReturnSuitWorkable : UnityEngine.KMonoBehaviour
        {
            public int CancelCalls { get; private set; }
            public int CreateCalls { get; private set; }
            public void CancelChore() => CancelCalls++;
            public void CreateChore() => CreateCalls++;
        }
    }

    public sealed class JetSuitLocker : UnityEngine.KMonoBehaviour { }
    public sealed class LeadSuitLocker : UnityEngine.KMonoBehaviour { }

    public sealed class KPrefabID : UnityEngine.KMonoBehaviour
    {
        public int InstanceID { get; set; }
        public bool Dead { get; set; }
        public bool HasTag(object tag) => Dead;
    }

    public sealed class KPrefabIDTracker
    {
        private static readonly KPrefabIDTracker instance = new();
        public Dictionary<int, KPrefabID> Instances { get; } = new();
        public static KPrefabIDTracker Get() => instance;
        public KPrefabID GetInstance(int id) => Instances.GetValueOrDefault(id);
    }

    public static class GameTags
    {
        public static object Dead { get; } = new();
    }

    public enum GameHashes
    {
        Died
    }

    public sealed class Assignable : UnityEngine.KMonoBehaviour
    {
        public bool Unassigned { get; private set; }
        public void Unassign() => Unassigned = true;
    }

    public sealed class Equippable
    {
        public object slot;
    }

    public sealed class Equipment
    {
        public UnityEngine.GameObject Target { get; set; }
        public Assignable Suit { get; set; }
        public UnityEngine.GameObject GetTargetGameObject() => Target;
        public Assignable GetAssignable(object slot) => Suit;
    }

    public sealed class Db
    {
        private static readonly Db instance = new();
        public static Db Get() => instance;
        public AssignableSlots AssignableSlots { get; } = new();
    }

    public sealed class AssignableSlots
    {
        public object Suit { get; } = new();
    }

    public static class ListPool<T, TOwner>
    {
        public sealed class PooledList : List<T>
        {
            public void Recycle() { }
        }

        public static PooledList Allocate() => new();
    }

    public sealed class SuitMarker : UnityEngine.KMonoBehaviour
    {
        public int Cell { get; set; }
        public PathFinder.PotentialPath.Flags PathFlag { get; set; } = PathFinder.PotentialPath.Flags.HasAtmoSuit;
        public List<SuitLocker> Lockers { get; } = new();
        public int RefreshCalls { get; set; }
        public void GetAttachedLockers(List<SuitLocker> lockers) => lockers.AddRange(Lockers);
        public static bool DoesTraversalDirectionRequireSuit(int source, int destination, Grid.SuitMarker.Flags flags) =>
            (destination > source) == ((flags & Grid.SuitMarker.Flags.Rotated) == 0);
    }

    public static class Grid
    {
        public static class SuitMarker
        {
            [Flags]
            public enum Flags { OnlyTraverseIfUnequipAvailable = 1, Operational = 2, Rotated = 4 }
        }

        private static readonly Dictionary<int, SuitMarker.Flags> markers = new();
        private static readonly Dictionary<int, PathFinder.PotentialPath.Flags> markerPathFlags = new();
        public static void SetMarker(int cell, SuitMarker.Flags flags,
            PathFinder.PotentialPath.Flags pathFlag = PathFinder.PotentialPath.Flags.HasAtmoSuit)
        {
            markers[cell] = flags;
            markerPathFlags[cell] = pathFlag;
        }
        public static void ClearMarkers()
        {
            markers.Clear();
            markerPathFlags.Clear();
        }
        public static int PosToCell(SuitNetworks.SuitMarker marker) => marker.Cell;

        public const int InvalidCell = -1;
        public static int WidthInCells = 256;
        public static byte[] WorldIdx;
        public static int PosToCell(UnityEngine.GameObject go) =>
            (int)go.transform.position.y * WidthInCells + (int)go.transform.position.x;
        public static void CellToXY(int cell, out int x, out int y)
        {
            x = cell % WidthInCells;
            y = cell / WidthInCells;
        }
        public static bool TryGetSuitMarkerFlags(int cell, out SuitMarker.Flags flags,
            out PathFinder.PotentialPath.Flags pathFlags)
        {
            markerPathFlags.TryGetValue(cell, out pathFlags);
            return markers.TryGetValue(cell, out flags);
        }
    }

    public static class PathFinder
    {
        public struct Path
        {
            public struct Node
            {
                public int cell;
                public NavType navType;
            }

            public List<Node> nodes;
        }

        public static bool ValidatePath() => throw new NotSupportedException();

        public struct PotentialPath
        {
            [Flags]
            public enum Flags : byte
            {
                None = 0, HasAtmoSuit = 1, HasJetPack = 2, HasOxygenMask = 4,
                PerformSuitChecks = 8, HasLeadSuit = 16
            }

            public int cell;
            public NavType navType;
            public Flags flags;
            public bool HasFlag(Flags flag) => (flags & flag) != 0;
            public bool HasAnyFlag(Flags flag) => HasFlag(flag);
        }
    }

    public enum NavType { Floor, Ladder }

    public static class PathProber { }

    public sealed class MinionPathFinderAbilities
    {
        public bool TraversePath() => throw new NotSupportedException("The stub harness does not run the game pathfinder.");
    }

    public sealed class WorkerBase : UnityEngine.KMonoBehaviour { }

    public sealed class Chore
    {
        public struct Precondition
        {
            public string id;
            public string description;
            public Predicate fn;
            public delegate bool Predicate(ref Context context, object data);
            public struct Context { public ConsumerState consumerState; }
        }
    }

    public sealed class ConsumerState { public Equipment equipment; }

    public sealed class WorkChore<T>
    {
        public List<(Chore.Precondition Condition, object Data)> Preconditions { get; } = new();
        public void AddPrecondition(Chore.Precondition condition, object data) => Preconditions.Add((condition, data));
    }

    public sealed class Navigator : UnityEngine.KMonoBehaviour
    {
        public PathFinder.PotentialPath.Flags flags = PathFinder.PotentialPath.Flags.HasAtmoSuit;
        public int StopCalls { get; private set; }
        public bool Stop() { StopCalls++; return true; }
    }

    public static class SuitWearer
    {
        public sealed class Instance
        {
            public int UnreserveCalls { get; private set; }
            public void UnreserveSuits() => UnreserveCalls++;
        }
    }

    public sealed class MinionIdentity : UnityEngine.KMonoBehaviour
    {
        public Equipment Equipment { get; set; }
        public Equipment GetEquipment() => Equipment;
    }

    public sealed class StubSuitReaction
    {
        public SuitMarker Marker { get; set; }
        public UnityEngine.GameObject Duplicant { get; set; }
    }

    internal static class SuitMarkerAccessPatch
    {
        internal static void GetReactableState(object reactable, out SuitMarker marker,
            out UnityEngine.GameObject duplicant)
        {
            var reaction = (StubSuitReaction)reactable;
            marker = reaction.Marker;
            duplicant = reaction.Duplicant;
        }

        internal static void RefreshMarker(SuitMarker marker) => marker.RefreshCalls++;
    }

    public enum NotificationType { BadMinor }

    public sealed class Notification
    {
        public Notification(string name, NotificationType type, Func<List<Notification>, object, string> tooltip) { }
    }

    public sealed class Notifier
    {
        public List<Notification> Notifications { get; } = new();
        public void Add(Notification notification) => Notifications.Add(notification);
    }

    public static class STRINGS
    {
        public static class MISC
        {
            public static class NOTIFICATIONS
            {
                public static class SUIT_DROPPED
                {
                    public const string NAME = "Suit dropped";
                    public const string TOOLTIP = "Suit dropped";
                }
            }
        }
    }
}

public sealed class BuildingComplete : UnityEngine.KMonoBehaviour { }

public static class Components
{
    public static List<BuildingComplete> BuildingCompletes { get; } = new();
    public static Cmps<global::MinionAssignablesProxy> MinionAssignablesProxy { get; } = new();
}

public sealed class Cmps<T>
{
    public List<T> Items { get; } = new();
}

public sealed class Game
{
    public static Game Instance = new Game();
}

public sealed class SaveGame : UnityEngine.KMonoBehaviour
{
    public static SaveGame Instance;
}
