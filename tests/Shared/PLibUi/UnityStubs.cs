// Unity core and Unity UI stubs. Objects keep their components and children so UI previews and
// tests can inspect what mod code builds.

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

        public void SetAsFirstSibling() => SetSiblingIndex(0);

        public void SetSiblingIndex(int index)
        {
            if (parent == null)
                return;
            parent.Children.Remove(this);
            parent.Children.Insert(index, this);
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

    public sealed class Canvas : Behaviour { }

    // Tests add prefabs here for mod code that searches loaded objects.
    public static class Resources
    {
        public static readonly List<Object> Loaded = new();
        public static T[] FindObjectsOfTypeAll<T>() where T : Object => Loaded.OfType<T>().ToArray();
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

namespace UnityEngine
{
    public sealed class Sprite
    {
        public string name;
    }
}

namespace UnityEngine.EventSystems
{
    public sealed class PointerEventData { }

    public interface IScrollHandler
    {
        void OnScroll(PointerEventData eventData);
    }
}

namespace UnityEngine.UI
{
    public class Graphic : Behaviour
    {
        public Color color = Color.white;
        public bool raycastTarget = true;
    }

    public class Image : Graphic
    {
        public enum Type { Simple, Sliced }

        public Sprite sprite;
        public Type type;
    }

    public sealed class GraphicRaycaster : Behaviour { }

    public sealed class Outline : Behaviour
    {
        public Color effectColor;
        public Vector2 effectDistance;
        public bool useGraphicAlpha = true;
    }

    public sealed class LayoutElement : Behaviour
    {
        public float minWidth = -1, preferredWidth = -1, flexibleWidth = -1;
        public float minHeight = -1, preferredHeight = -1, flexibleHeight = -1;
        public int layoutPriority = 1;
        public bool ignoreLayout;
    }

    public sealed class RectMask2D : Behaviour { }

    public sealed class Mask : Behaviour
    {
        public bool showMaskGraphic = true;
    }

    public class Selectable : Behaviour
    {
        public enum Transition { None, ColorTint }

        public Graphic targetGraphic;
        public Transition transition = Transition.ColorTint;
    }

    public sealed class Button : Selectable
    {
        public sealed class ButtonClickedEvent
        {
            private Action listeners;
            public void AddListener(Action listener) => listeners += listener;
            public void Invoke() => listeners?.Invoke();
        }

        public ButtonClickedEvent onClick { get; } = new();
    }

    public sealed class ScrollRect : Behaviour
    {
        public RectTransform viewport;
        public RectTransform content;
        public bool vertical;
        public int ScrollEvents { get; private set; }
        public void OnScroll(EventSystems.PointerEventData eventData) => ScrollEvents++;
    }
}
