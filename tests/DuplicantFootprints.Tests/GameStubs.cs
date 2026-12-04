global using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

public abstract class KMonoBehaviour
{
    public Dictionary<Type, object> Components { get; } = new();
    public int Cell { get; set; }
    private readonly Dictionary<int, Action<object>> callbacks = new();

    public T GetComponent<T>() where T : class =>
        Components.TryGetValue(typeof(T), out object component) ? component as T : null;

    protected virtual void OnSpawn() { }
    protected virtual void OnCleanUp() { }
    protected void Subscribe(int hash, Action<object> callback) => callbacks[hash] = callback;
    public void Trigger(int hash, object data = null) => callbacks[hash](data);

    public void TestSpawn() => OnSpawn();
    public void TestCleanUp() => OnCleanUp();
}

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

public sealed class MinionIdentity { }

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
    Died
}

public static class Grid
{
    public static byte[] WorldIdx { get; } = new byte[100];
    public static bool IsValidCell(int cell) => cell >= 0 && cell < WorldIdx.Length;
    public static int PosToCell(KMonoBehaviour behaviour) => behaviour.Cell;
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

    internal static class Overlay
    {
        internal static void Reset() { }
    }
}
