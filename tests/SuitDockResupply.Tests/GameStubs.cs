using System.Reflection;

namespace UnityEngine
{
    public sealed class GameObject
    {
        private readonly List<KMonoBehaviour> components = new();

        public T AddOrGet<T>() where T : KMonoBehaviour, new()
        {
            T existing = GetComponent<T>();
            if (existing != null)
                return existing;
            var component = new T { gameObject = this };
            components.Add(component);
            component.TestPrefabInit();
            return component;
        }

        public T GetComponent<T>() where T : class => components.OfType<T>().FirstOrDefault();
    }
}

public class KMonoBehaviour
{
    public static bool isLoadingScene;
    private readonly Dictionary<int, Action<object>> handlers = new();
    public UnityEngine.GameObject gameObject;
    public bool Stored;

    public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    public bool HasTag(string tag) => Stored;
    protected virtual void OnPrefabInit() { }
    protected virtual void OnCleanUp() { }
    protected int Subscribe(int hash, Action<object> handler)
    {
        handlers[hash] = handler;
        return hash;
    }

    public void TestPrefabInit() => OnPrefabInit();
    public void TestCleanUp() => OnCleanUp();
    public void TestTrigger(int hash) => handlers[hash](null);
}

public interface ISaveLoadable { }

public sealed class Ref<T> where T : KMonoBehaviour
{
    private readonly T value;
    public Ref(T value) => this.value = value;
    public T Get() => value;
    public int GetId() => value.GetComponent<KPrefabID>().InstanceID;
}

public class Assignable : KMonoBehaviour { }
public sealed class Equippable : Assignable
{
    public bool isEquipped;
}

public sealed class KPrefabID : KMonoBehaviour
{
    private static int nextId;
    public int InstanceID = ++nextId;
}

public sealed class SuitLocker : KMonoBehaviour
{
    public KPrefabID Outfit;
    public int Requests;
    public KPrefabID GetStoredOutfit() => Outfit;
    public void ConfigRequestSuit() => Requests++;
}

public sealed class Equipment
{
    public Assignable Suit;
    public Assignable GetAssignable(object slot) => Suit;
}

public sealed class Db
{
    private static readonly Db instance = new();
    public static Db Get() => instance;
    public Slots AssignableSlots = new();
    public sealed class Slots
    {
        public object Suit = new();
    }
}

public static class GameTags
{
    public const string Stored = "Stored";
}

public enum GameHashes
{
    UnequippedItemEquippable = -170173755,
}

public sealed class Game
{
    public static Game Instance = new();
}

public sealed class SuitLockerConfig { }
public sealed class JetSuitLockerConfig { }
public sealed class LeadSuitLockerConfig { }
public sealed class OxygenMaskLockerConfig { }
public sealed class AtmoSuitConfig { }
public sealed class JetSuitConfig { }
public sealed class LeadSuitConfig { }
public sealed class OxygenMaskConfig { }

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
    public sealed class Harmony { }
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type type, string name) { }
    }
    public static class AccessTools
    {
        public static MethodInfo Method(Type type, string name) => type.GetMethod(name);
    }
}

namespace KMod
{
    public abstract class UserMod2
    {
        public virtual void OnLoad(HarmonyLib.Harmony harmony) { }
    }
}

namespace PeterHan.PLib.Core
{
    public static class PUtil
    {
        public static void InitLibrary(bool log) { }
    }
}
