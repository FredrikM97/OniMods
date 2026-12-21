global using Tag = System.String;
global using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HarmonyLib
{
    public static class AccessTools
    {
        public delegate ref F FieldRef<T, F>(T instance);

        public static FieldRef<T, F> FieldRefAccess<T, F>(string name)
        {
            object accessor = name switch
            {
                "fetches" => new FieldRef<CreatureDeliveryPoint, List<FetchOrder2>>(CreatureDeliveryPoint.FetchesRef),
                "reservations" => new FieldRef<FetchAreaChore.StatesInstance, List<FetchAreaChore.StatesInstance.Reservation>>(
                    FetchAreaChore.StatesInstance.ReservationsRef),
                _ => throw new MissingFieldException(name)
            };
            return (FieldRef<T, F>)accessor;
        }
    }
}

namespace KSerialization
{
    public enum MemberSerialization { OptIn }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class SerializationConfigAttribute : Attribute
    {
        public SerializationConfigAttribute(MemberSerialization serialization) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeAttribute : Attribute { }
}

namespace UnityEngine
{
    public sealed class GameObject
    {
        private readonly Dictionary<Type, KMonoBehaviour> components = new();
        private readonly Dictionary<Type, int> componentLookups = new();
        public int Cell;

        public T AddComponent<T>() where T : KMonoBehaviour, new()
        {
            var component = new T { gameObject = this };
            components.Add(typeof(T), component);
            return component;
        }

        public T GetComponent<T>() where T : class
        {
            Type type = typeof(T);
            componentLookups[type] = componentLookups.GetValueOrDefault(type) + 1;
            return components.GetValueOrDefault(type) as T;
        }

        public int GetLookupCount<T>() where T : class => componentLookups.GetValueOrDefault(typeof(T));
    }
}

public abstract class KMonoBehaviour
{
    public UnityEngine.GameObject gameObject;
    public bool isSpawned = true;
    public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    public bool HasTag(Tag tag) => GetComponent<KPrefabID>().HasTag(tag);
    protected virtual void OnPrefabInit() { }
    protected virtual void OnCleanUp() { }
    public void InitializeForTest() => OnPrefabInit();
}

public interface ISim4000ms
{
    void Sim4000ms(float dt);
}

public interface ISaveLoadable { }

public sealed class Ref<T> where T : class
{
    private readonly T value;
    public Ref(T value) => this.value = value;
    public T Get() => value;
}

public sealed class KPrefabID : KMonoBehaviour
{
    public static int HashLookups;
    public Tag PrefabTag;
    public HashSet<Tag> Tags = new();
    public new bool HasTag(Tag tag) => Tags.Contains(tag);
    public override bool Equals(object obj) => obj is KPrefabID prefab && PrefabTag == prefab.PrefabTag;
    public override int GetHashCode()
    {
        HashLookups++;
        return PrefabTag.GetHashCode();
    }
}

public static class GameTags
{
    public const Tag Dead = "Dead";
    public const Tag MarkedForMove = "MarkedForMove";
    public const Tag Stored = "Stored";
    public const Tag Trapped = "Trapped";

    public static class Creatures
    {
        public const Tag Bagged = "Bagged";
        public const Tag Deliverable = "Deliverable";
    }
}

public sealed class Capturable : KMonoBehaviour
{
    public int MarkCalls;
    public int CapturabilityChecks;
    public bool allowCapture = true;
    public bool IsMarkedForCapture { get; private set; }

    public bool IsCapturable()
    {
        CapturabilityChecks++;
        return allowCapture && !HasTag(GameTags.Stored) &&
            !HasTag(GameTags.Trapped) && !HasTag(GameTags.Creatures.Bagged);
    }

    public void MarkForCapture(bool mark) => MarkForCapture(mark, new PrioritySetting { Value = 5 });

    public void MarkForCapture(bool mark, PrioritySetting priority, bool updateMarkedPriority = false)
    {
        MarkCalls++;
        mark = mark && IsCapturable();
        if (mark && (!IsMarkedForCapture || updateMarkedPriority))
            GetComponent<Prioritizable>().Priority = priority;
        IsMarkedForCapture = mark;
    }
}

public sealed class Movable : KMonoBehaviour
{
    public bool IsMarkedForMove;
}

public sealed class Pickupable : KMonoBehaviour
{
    public KPrefabID KPrefabID => GetComponent<KPrefabID>();
    public int? CachedCellOverride;
    public int cachedCell => CachedCellOverride ?? gameObject.Cell;
    public bool IsReachable() => MinionGroupProber.Get().IsReachable(this);
    public void UpdateCachedCell(int cell)
    {
        CachedCellOverride = cell;
    }
}

public sealed class Storage : KMonoBehaviour
{
    public List<UnityEngine.GameObject> items = new();
}

public sealed class TreeFilterable : KMonoBehaviour
{
    public HashSet<Tag> Tags = new();
    public Action<HashSet<Tag>> OnFilterChanged;
    public HashSet<Tag> GetTags() => Tags;
    public void UpdateFilters(HashSet<Tag> tags)
    {
        Tags.Clear();
        Tags.UnionWith(tags);
        OnFilterChanged?.Invoke(Tags);
    }
}

public struct PrioritySetting : IComparable<PrioritySetting>
{
    public int Value;
    public int CompareTo(PrioritySetting other) => Value.CompareTo(other.Value);
}

public sealed class Prioritizable : KMonoBehaviour
{
    public PrioritySetting Priority = new() { Value = 5 };
    public PrioritySetting GetMasterPriority() => Priority;
}

public sealed class BaggableCritterCapacityTracker : KMonoBehaviour
{
    public int cavityOffset;
    public bool filteredCount = true;
    public int creatureLimit;
    public int storedCreatureCount;
    public void RefreshCreatureCount() { }
}

public sealed class CreatureDeliveryPoint : KMonoBehaviour
{
    public BaggableCritterCapacityTracker critterCapacity => GetComponent<BaggableCritterCapacityTracker>();
    public CreatureDeliveryPoint smi => this;
    public bool Operational = true;
    public List<FetchOrder2> Fetches = new();
    public static ref List<FetchOrder2> FetchesRef(CreatureDeliveryPoint point) => ref point.Fetches;

    public static class States
    {
        public static bool ShouldBeOn(CreatureDeliveryPoint point) => point.Operational;
    }
}

public sealed class FetchOrder2
{
    public List<FetchChore> Chores = new();
}

public sealed class FetchChore
{
    public enum MatchCriteria { MatchID, MatchTags }

    public Pickupable fetchTarget;
    public UnityEngine.GameObject fetcher;
    public MatchCriteria criteria;
    public HashSet<Tag> tags = new();
    public Tag tagsFirst;
    public bool Active = true;
    public bool InProgress() => Active;
}

public sealed class ChoreDriver : KMonoBehaviour
{
    public object CurrentChore;
    public object GetCurrentChore() => CurrentChore;
}

public sealed class FetchAreaChore
{
    public sealed class StatesInstance
    {
        public struct Reservation
        {
            public Pickupable pickupable;
        }

        public struct Delivery
        {
            public FetchChore chore;
            public Storage destination;
        }

        public List<Reservation> reservations = new();
        public List<Delivery> deliveries = new();
        public static ref List<Reservation> ReservationsRef(StatesInstance instance) => ref instance.reservations;
    }

    public StatesInstance smi = new();
}

public sealed class CavityInfo { }

public sealed class RoomProber
{
    public Dictionary<int, CavityInfo> Rooms = new();
    public readonly List<int> Queries = new();
    public CavityInfo GetCavityForCell(int cell)
    {
        Queries.Add(cell);
        return Rooms.GetValueOrDefault(cell);
    }
}

public sealed class GameClock
{
    public static GameClock Instance;
    public int Cycle;
    public int GetCycle() => Cycle;
}

public sealed class Game
{
    public static Game Instance = new();
    public RoomProber roomProber = new();
}

public sealed class MinionGroupProber
{
    public static MinionGroupProber Instance = new();
    public HashSet<int> Unreachable = new();
    public readonly List<KMonoBehaviour> Checked = new();
    public static MinionGroupProber Get() => Instance;
    public bool IsReachable(KMonoBehaviour component)
    {
        Checked.Add(component);
        return !Unreachable.Contains(Grid.PosToCell(component));
    }
}

public static class Grid
{
    public static byte[] WorldIdx = new byte[100];
    public static int PosToCell(KMonoBehaviour component) => component.gameObject.Cell;
    public static int OffsetCell(int cell, int offset) => cell + offset;
    public static bool IsValidCell(int cell) => cell >= 0 && cell < WorldIdx.Length;
}

public static class Components
{
    // Mirrors the game's Cmps<T>: Add/Remove raise events and Register replays existing items.
    public sealed class Cmps<T>
    {
        public List<T> Items = new();
        public event Action<T> OnAdd;
        public event Action<T> OnRemove;
        public int AddSubscriberCount => OnAdd?.GetInvocationList().Length ?? 0;

        public void Add(T cmp)
        {
            Items.Add(cmp);
            OnAdd?.Invoke(cmp);
        }

        public void Remove(T cmp)
        {
            if (Items.Remove(cmp))
                OnRemove?.Invoke(cmp);
        }

        public void Register(Action<T> onAdd, Action<T> onRemove)
        {
            OnAdd += onAdd;
            OnRemove += onRemove;
            foreach (T item in Items.ToArray())
                OnAdd?.Invoke(item);
        }

        public void Unregister(Action<T> onAdd, Action<T> onRemove)
        {
            OnAdd -= onAdd;
            OnRemove -= onRemove;
        }
    }

    public static Cmps<Capturable> Capturables = new();

    public static class Pickupables
    {
        public static List<Pickupable> Items = new();
    }
}
