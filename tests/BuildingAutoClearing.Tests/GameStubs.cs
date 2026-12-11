global using Xunit;
using BuildingAutoClearing;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace UnityEngine
{
    public sealed class GameObject
    {
        private readonly Dictionary<Type, object> components = new();
        public Transform transform { get; } = new();
        public bool Active { get; private set; }

        public T AddComponent<T>() where T : class, new()
        {
            var component = new T();
            if (component is KMonoBehaviour behaviour)
                behaviour.gameObject = this;
            components[typeof(T)] = component;
            if (component is Building building)
                components[typeof(Building)] = building;
            return component;
        }

        public T GetComponent<T>() where T : class => components.GetValueOrDefault(typeof(T)) as T;
        public void SetActive(bool active) => Active = active;
    }

    public sealed class Transform
    {
        public Vector3 Position;
        public void SetPosition(Vector3 position) => Position = position;
    }

    public struct Vector3
    {
        public int Cell;
        public float z;
    }
}

public abstract class KMonoBehaviour
{
    private readonly Dictionary<int, Action<object>> callbacks = new();
    public UnityEngine.GameObject gameObject = new();
    protected bool isSpawned;
    public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    protected void Subscribe(int hash, Action<object> callback) => callbacks[hash] = callback;
    public void Trigger(GameHashes hash, object data = null)
    {
        if (callbacks.TryGetValue((int)hash, out Action<object> callback))
            callback(data);
    }
    protected virtual void OnPrefabInit() { }
    protected virtual void OnSpawn() { }
    protected virtual void OnCleanUp() { }
    public void TestPrefabInit() => OnPrefabInit();
    public void TestSpawn() { isSpawned = true; OnSpawn(); }
    public void TestCleanUp() { OnCleanUp(); isSpawned = false; }
}

public interface ISaveLoadable { }

public class Building : KMonoBehaviour
{
    public int[] PlacementCells;
    public int[] RotatedCells;
    public Extents Bounds;
    public Extents RotatedBounds;
    public Extents GetExtents() => Bounds;
    public void RefreshCells()
    {
        if (RotatedCells == null)
            return;
        PlacementCells = RotatedCells;
        Bounds = RotatedBounds;
    }
}

public sealed class RocketModule : KMonoBehaviour
{
    public void MoveToSpace()
    {
        gameObject.transform.SetPosition(new UnityEngine.Vector3 { Cell = -1 });
        RocketMoveToSpacePatch.Postfix(this);
    }

    public void MoveToPad(int cell)
    {
        gameObject.transform.SetPosition(new UnityEngine.Vector3 { Cell = cell });
        GetComponent<Building>().RefreshCells();
        RocketMoveToPadPatch.Postfix(this);
    }
}

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string methodName) { }
    }
}

public sealed class BuildingDef
{
    public bool IsFoundation;
    public bool IsTilePiece;
    public ObjectLayer ObjectLayer;
}

public struct Extents
{
    public int x, y, width, height;
}

public enum ObjectLayer
{
    Building,
    FoundationTile,
    Backwall,
    DigPlacer,
    Construction
}

public static class Grid
{
    public const int WidthInCells = 10;
    public const int HeightInCells = 10;
    public static bool[] Solid = new bool[100];
    public static bool[] Foundation = new bool[100];
    public static byte[] WorldIdx = new byte[100];
    public static Element[] Element = Enumerable.Range(0, 100).Select(_ => new Element()).ToArray();
    public static UnityEngine.GameObject[,] Objects = new UnityEngine.GameObject[100, 5];
    public static ObjectLayer[] ObjectLayers = Enum.GetValues<ObjectLayer>();
    public static bool IsValidCell(int cell) => cell >= 0 && cell < 100;
    public static bool IsValidCellInWorld(int cell, int world) => IsValidCell(cell) && WorldIdx[cell] == world;
    public static void CellToXY(int cell, out int x, out int y) { x = cell % WidthInCells; y = cell / WidthInCells; }
    public static bool IsCellOffsetValid(int origin, int x, int y)
    {
        CellToXY(origin, out int originX, out int originY);
        return originX + x >= 0 && originX + x < WidthInCells &&
            originY + y >= 0 && originY + y < HeightInCells;
    }
    public static int OffsetCell(int origin, int x, int y) => origin + x + y * WidthInCells;
    public static int PosToCell(KMonoBehaviour behaviour) => behaviour.gameObject.transform.Position.Cell;
    public static int PosToCell(UnityEngine.GameObject gameObject) => gameObject.transform.Position.Cell;
    public static UnityEngine.Vector3 CellToPosCBC(int cell, SceneLayer layer) => new() { Cell = cell };
    public enum SceneLayer { Move }
}

public sealed class Element
{
    public bool IsSolid = true;
    public byte hardness;
}

public struct PrioritySetting
{
    public int Value;
}

public sealed class Prioritizable : KMonoBehaviour
{
    public PrioritySetting Priority = new() { Value = 5 };
    public int ReadCount;
    private int refCount;
    public static void AddRef(UnityEngine.GameObject go) => go.GetComponent<Prioritizable>()?.AddRef();
    public void AddRef() => refCount++;
    public bool IsPrioritizable() => refCount > 0;
    public PrioritySetting GetMasterPriority() { ReadCount++; return Priority; }
    public void SetMasterPriority(PrioritySetting priority) => Priority = priority;
}

public sealed class Constructable { }

public sealed class Diggable
{
    public int digTypeFlags;
    public int ChoreResetCount;
    public enum DiggableType { Tile = 1, Backwall = 2 }
    public void SetDigTypeFlags(int flags, bool resetChore = false)
    {
        if (flags != digTypeFlags && resetChore)
            ChoreResetCount++;
        digTypeFlags = flags;
    }
}

public struct Tag
{
    public Tag(string name) { }
}

public static class Assets
{
    public static UnityEngine.GameObject DigPrefab = new();
    public static UnityEngine.GameObject GetPrefab(Tag tag) => DigPrefab;
}

public static class Util
{
    public static UnityEngine.GameObject KInstantiate(UnityEngine.GameObject prefab)
    {
        var marker = new UnityEngine.GameObject();
        marker.AddComponent<Diggable>();
        marker.AddComponent<Prioritizable>();
        return marker;
    }
}

public sealed class HandleVector<T>
{
    public struct Handle
    {
        internal int Id;
        public bool IsValid() => Id != 0;
    }
}

public sealed class GameScenePartitioner
{
    private readonly Dictionary<int, (Extents Bounds, Action<object, object> Callback, object Context)> entries = new();
    private int nextId;
    public static GameScenePartitioner Instance = new();
    public object solidChangedLayer = new();
    public int WatcherCount => entries.Count;
    public HandleVector<int>.Handle Add(string name, object obj, int x, int y, int width, int height,
        object layer, Action<object, object> callback, object context)
    {
        int id = ++nextId;
        entries.Add(id, (new Extents { x = x, y = y, width = width, height = height }, callback, context));
        return new HandleVector<int>.Handle { Id = id };
    }

    public void Free(ref HandleVector<int>.Handle handle)
    {
        Assert.True(entries.Remove(handle.Id));
        handle = default;
    }

    public void ChangeSolid(int cell)
    {
        Grid.Solid[cell] = true;
        int x = cell % Grid.WidthInCells;
        int y = cell / Grid.WidthInCells;
        foreach (var entry in entries.Values.ToArray())
        {
            Extents bounds = entry.Bounds;
            if (x >= bounds.x && x < bounds.x + bounds.width && y >= bounds.y && y < bounds.y + bounds.height)
                entry.Callback(entry.Context, null);
        }
    }
}

public struct SchedulerEntry
{
    public sealed class Details
    {
        public Action<object> callback;
        public object callbackData;
    }

    public Details details;
}

public struct SchedulerHandle
{
    internal GameScheduler Scheduler;
    internal int Id;
    public SchedulerEntry entry;
    public bool IsValid => Scheduler != null;
    public void ClearScheduler()
    {
        Scheduler?.Cancel(Id);
        Scheduler = null;
    }
}

public sealed class GameScheduler
{
    private readonly Dictionary<int, (float Time, SchedulerEntry.Details Details)> pending = new();
    private int nextId;
    private float time;
    public static GameScheduler Instance = new();
    public int PendingCount => pending.Values.Count(entry => entry.Details.callback != null);
    public int RetainedContextCount => pending.Values.Count(entry => entry.Details.callbackData != null);
    public int ScheduledCount;
    public SchedulerHandle Schedule(string name, float delay, Action<object> callback, object context)
    {
        int id = ++nextId;
        ScheduledCount++;
        var details = new SchedulerEntry.Details { callback = callback, callbackData = context };
        pending.Add(id, (time + delay, details));
        return new SchedulerHandle { Scheduler = this, Id = id, entry = new SchedulerEntry { details = details } };
    }

    internal void Cancel(int id) => pending[id].Details.callback = null;

    public void Advance(float dt)
    {
        time += dt;
        foreach (int id in pending.Where(entry => entry.Value.Time <= time).Select(entry => entry.Key).ToArray())
        {
            var entry = pending[id];
            pending.Remove(id);
            entry.Details.callback?.Invoke(entry.Details.callbackData);
        }
    }
}

public enum GameHashes { RefreshUserMenu, CopySettings, Rotated }

public sealed class Game
{
    public static Game Instance = new();
    public UserMenu userMenu = new();
}

public sealed class UserMenu
{
    public List<KIconButtonMenu.ButtonInfo> Buttons = new();
    public void AddButton(UnityEngine.GameObject target, KIconButtonMenu.ButtonInfo button) => Buttons.Add(button);
}

public static class KIconButtonMenu
{
    public sealed class ButtonInfo
    {
        public Action OnClick;
        public ButtonInfo(string iconName, string text, Action on_click, string tooltipText) => OnClick = on_click;
    }
}

public sealed class KSelectable : KMonoBehaviour
{
    public Guid ReplaceStatusItem(Guid handle, StatusItem item, object data) => handle == Guid.Empty ? Guid.NewGuid() : handle;
    public Guid RemoveStatusItem(Guid handle) => Guid.Empty;
}

public sealed class StatusItem
{
    public enum IconType { Info }
    public Func<string, object, string> resolveTooltipCallback;
    public StatusItem(string id, string name, string tooltip, string icon, IconType iconType,
        NotificationType notificationType, bool allowMultiples, object overlay, bool showWorldIcon,
        Func<string, object, string> resolve_string_callback)
    { }
}

public enum NotificationType { Neutral }

public static class OverlayModes
{
    public static class None
    {
        public static object ID = new();
    }
}

public readonly struct LocString
{
    private readonly string text;
    private LocString(string text) => this.text = text;
    public static implicit operator LocString(string text) => new(text);
    public static implicit operator string(LocString text) => text.text;
}

namespace KSerialization
{
    public enum MemberSerialization { OptIn }
    public sealed class SerializationConfigAttribute : Attribute
    {
        public SerializationConfigAttribute(MemberSerialization serialization) { }
    }
    public sealed class SerializeAttribute : Attribute { }
}
