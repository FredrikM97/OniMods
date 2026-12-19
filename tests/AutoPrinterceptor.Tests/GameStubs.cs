global using Xunit;

namespace KSerialization
{
    public enum MemberSerialization { OptIn }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class SerializationConfigAttribute : Attribute
    {
        public SerializationConfigAttribute(MemberSerialization value) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeAttribute : Attribute { }
}

namespace UnityEngine
{
    public sealed class GameObject
    {
        private readonly Dictionary<Type, KMonoBehaviour> components = new();
        public object Smi;

        public T AddComponent<T>() where T : KMonoBehaviour, new()
        {
            var component = new T { gameObject = this };
            components.Add(typeof(T), component);
            return component;
        }

        public T GetComponent<T>() where T : class => components.GetValueOrDefault(typeof(T)) as T;
        public T GetSMI<T>() where T : class => Smi as T;
    }
}

public abstract class KMonoBehaviour
{
    public UnityEngine.GameObject gameObject;
    public bool isSpawned = true;

    public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    protected virtual void OnPrefabInit() { }
    protected virtual void OnSpawn() { }
    protected virtual void OnCleanUp() { }
    protected void Subscribe(int hash, Action<object> callback) { }
    public void TestPrefabInit() => OnPrefabInit();
    public void TestSpawn() => OnSpawn();
}

public interface ISim1000ms
{
    void Sim1000ms(float dt);
}

public interface ISaveLoadable { }

public enum GameHashes { RefreshUserMenu }
public enum NotificationType { Neutral }
public struct HashedString { }

public sealed class LocString
{
    private readonly string value;
    private LocString(string value) => this.value = value;
    public static implicit operator LocString(string value) => new(value);
    public static implicit operator string(LocString value) => value.value;
}

public sealed class StatusItem
{
    public enum IconType { Info }

    private readonly Func<string, object, string> resolve;
    public Func<string, object, string> resolveTooltipCallback;

    public StatusItem(string id, LocString name, LocString tooltip, string icon, IconType iconType,
        NotificationType notificationType, bool allowMultiples, HashedString overlay, bool showWorldIcon,
        Func<string, object, string> resolve_string_callback)
    {
        resolve = resolve_string_callback;
    }

    public string Resolve(string text, object data) => resolve(text, data);
}

public sealed class KSelectable : KMonoBehaviour
{
    public StatusItem CurrentStatus;

    public Guid ReplaceStatusItem(Guid oldHandle, StatusItem status, object data)
    {
        CurrentStatus = status;
        return Guid.NewGuid();
    }

    public Guid RemoveStatusItem(Guid handle)
    {
        CurrentStatus = null;
        return Guid.Empty;
    }
}

public static class OverlayModes
{
    public static class None
    {
        public static readonly HashedString ID = new();
    }
}

public static class KIconButtonMenu
{
    public sealed class ButtonInfo
    {
        public ButtonInfo(string iconName, string text, Action on_click, string tooltipText) { }
    }
}

public sealed class UserMenu
{
    public void AddButton(UnityEngine.GameObject gameObject, KIconButtonMenu.ButtonInfo info) { }
}

public sealed class Game
{
    public static Game Instance = new();
    public UserMenu userMenu = new();
}

public sealed class Immigration
{
    public static Immigration Instance = new();
    public bool ImmigrantsAvailable;
}

public sealed class ImmigrantScreen
{
    public static ImmigrantScreen instance = new();
    public bool Active;
    public bool IsScreenActive() => Active;
}

public sealed class HijackedHeadquarters
{
    public const int MAX_INTERCEPT_CHARGES = 3;

    public sealed class State<T>
    {
        public T Value;
        public T Get(Instance instance) => Value;
    }

    public sealed class StateMachine
    {
        public State<bool> passcodeUnlocked = new();
        public readonly object operational = new();
        public State<int> interceptCharges = new();
    }

    public sealed class Instance
    {
        public readonly StateMachine sm = new();
        public bool Operational = true;
        public int InterceptCount;
        public bool SuppressionObserved;

        public bool IsInsideState(object state) => Operational;

        public void Intercept()
        {
            SuppressionObserved = AutoPrinterceptor.AutoIntercept.SuppressDeselect;
            InterceptCount++;
        }
    }
}
