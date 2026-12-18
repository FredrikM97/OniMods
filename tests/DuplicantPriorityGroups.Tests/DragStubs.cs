namespace UnityEngine
{
    public class Object
    {
        public static void Destroy(GameObject go)
        {
            go.SetActive(false);
            go.transform.SetParent(null, false);
        }

        public static GameObject Instantiate(GameObject original, Transform parent, bool worldPositionStays)
        {
            GameObject copy = original.Clone();
            copy.transform.SetParent(parent, false);
            return copy;
        }

        internal Object Copy() => (Object)MemberwiseClone();
    }

    public class Component : Object
    {
        public readonly Dictionary<Type, object> Attached = new();
        public GameObject gameObject;
        public Transform transform => gameObject.transform;

        public T GetComponent<T>() where T : class
        {
            return Attached.TryGetValue(typeof(T), out object value)
                ? value as T : gameObject?.Find<T>();
        }

        // Like Unity, inactive objects are skipped.
        public T GetComponentInParent<T>() where T : class
        {
            for (Transform node = transform; node != null; node = node.parent)
            {
                if (!node.gameObject.activeInHierarchy)
                    continue;
                T component = node.gameObject.GetComponent<T>();
                if (component != null)
                    return component;
            }
            return null;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class =>
            gameObject.Descendants<T>().ToArray();
        public T GetComponentInChildren<T>() where T : class => GetComponentsInChildren<T>(true).FirstOrDefault();
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
    }
    public class MonoBehaviour : Behaviour { }
    public sealed class CanvasRenderer
    {
        private Color color = Color.white;
        public Color GetColor() => color;
        public void SetColor(Color value) => color = value;
    }
    public enum HideFlags { None, DontUnloadUnusedAsset = 32 }
    public class ScriptableObject : Object
    {
        public HideFlags hideFlags;
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new();
    }
    public class Camera : Component { }
    public sealed class Sprite { public string name; }
    public sealed class Canvas : Component
    {
        public Canvas rootCanvas => GetComponentInParent<Canvas>();
    }

    public sealed class GameObject
    {
        private readonly List<Component> components = new();
        public string name;
        public readonly RectTransform transform;
        public bool activeSelf = true;
        public bool activeInHierarchy => activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy);

        public GameObject(string name = "", params Type[] types)
        {
            this.name = name;
            transform = new RectTransform { gameObject = this };
            components.Add(transform);
            foreach (Type type in types)
                if (type != typeof(RectTransform))
                    AddComponent(type);
        }

        public T AddComponent<T>() where T : Component, new() => (T)AddComponent(typeof(T));

        private Component AddComponent(Type type)
        {
            var component = (Component)Activator.CreateInstance(type);
            component.gameObject = this;
            components.Add(component);
            return component;
        }

        internal GameObject Clone()
        {
            var copy = new GameObject(name) { activeSelf = activeSelf };
            RectTransform from = transform, to = copy.transform;
            to.anchorMin = from.anchorMin;
            to.anchorMax = from.anchorMax;
            to.pivot = from.pivot;
            to.sizeDelta = from.sizeDelta;
            to.anchoredPosition = from.anchoredPosition;
            to.localScale = from.localScale;
            foreach (Component component in components)
            {
                if (component == transform)
                    continue;
                var clone = (Component)component.Copy();
                clone.gameObject = copy;
                copy.components.Add(clone);
            }
            foreach (Transform child in transform.Children)
                child.gameObject.Clone().transform.SetParent(to, false);
            return copy;
        }

        internal T Find<T>() where T : class => components.OfType<T>().FirstOrDefault();
        internal IEnumerable<T> Descendants<T>() where T : class
        {
            foreach (T component in components.OfType<T>())
                yield return component;
            foreach (Transform child in transform.Children)
                foreach (T component in child.gameObject.Descendants<T>())
                    yield return component;
        }
        public T GetComponent<T>() where T : class => Find<T>();
        public T GetComponentInParent<T>() where T : class => transform.GetComponentInParent<T>();
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class => Descendants<T>().ToArray();
        public void SetActive(bool active) => activeSelf = active;
        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class
        {
            T found = Find<T>();
            if (found != null)
                return found;
            foreach (Transform child in transform.Children)
            {
                if (!includeInactive && !child.gameObject.activeInHierarchy)
                    continue;
                found = child.gameObject.GetComponentInChildren<T>(includeInactive);
                if (found != null)
                    return found;
            }
            return null;
        }
    }

    public static class GameObjectExtensions
    {
        public static T AddOrGet<T>(this GameObject go) where T : Component, new() =>
            go.GetComponent<T>() ?? go.AddComponent<T>();
    }

    public class Transform : Component
    {
        public Transform parent;
        internal readonly List<Transform> Children = new();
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
        public void SetAsLastSibling()
        {
            parent.Children.Remove(this);
            parent.Children.Add(this);
            SiblingMoves++;
        }
        internal int SiblingMoves;
        public int childCount => Children.Count;
        public Transform GetChild(int index) => Children[index];
        public void SetSiblingIndex(int index)
        {
            parent.Children.Remove(this);
            parent.Children.Insert(index, this);
        }
        public int GetSiblingIndex() => parent.Children.IndexOf(this);
        public Transform Find(string name)
        {
            int separator = name.IndexOf('/');
            return separator < 0
                ? Children.Find(child => child.gameObject.name == name)
                : Find(name.Substring(0, separator))?.Find(name.Substring(separator + 1));
        }
        public Vector3 localScale = Vector3.one;
        public Vector3 lossyScale
        {
            get
            {
                Vector3 outer = parent == null ? Vector3.one : parent.lossyScale;
                return new Vector3(outer.x * localScale.x, outer.y * localScale.y, outer.z * localScale.z);
            }
        }
        public Vector3 localEulerAngles;
        public virtual Vector3 localPosition { get; set; }
        public Vector3 position
        {
            get => parent == null ? localPosition : parent.TransformPoint(localPosition);
            set => localPosition = parent == null ? value : parent.InverseTransformPoint(value);
        }
        public Vector3 TransformPoint(Vector3 point) => position + TransformVector(point);
        public Vector3 InverseTransformPoint(Vector3 point) => InverseTransformVector(point - position);
        public Vector3 TransformVector(Vector3 point)
        {
            var scaled = new Vector3(point.x * localScale.x, point.y * localScale.y, point.z * localScale.z);
            return parent == null ? scaled : parent.TransformVector(scaled);
        }
        public Vector3 InverseTransformVector(Vector3 vector)
        {
            Vector3 local = parent == null ? vector : parent.InverseTransformVector(vector);
            return new Vector3(local.x / localScale.x, local.y / localScale.y, local.z / localScale.z);
        }
    }

    public sealed class RectTransform : Transform
    {
        public Rect rect
        {
            get
            {
                float width = sizeDelta.x + ParentWidth * (anchorMax.x - anchorMin.x);
                float height = sizeDelta.y + ParentHeight * (anchorMax.y - anchorMin.y);
                return new Rect(-pivot.x * width, -pivot.y * height, width, height);
            }
            set
            {
                SetSizeWithCurrentAnchors(Axis.Horizontal, value.width);
                SetSizeWithCurrentAnchors(Axis.Vertical, value.height);
                pivot = new Vector2(-value.xMin / value.width, -value.yMin / value.height);
            }
        }
        private float ParentWidth => (parent as RectTransform)?.rect.width ?? 0;
        private float ParentHeight => (parent as RectTransform)?.rect.height ?? 0;
        public Vector2 anchorMin;
        public Vector2 anchorMax;
        public Vector2 offsetMin;
        public Vector2 offsetMax;
        public Vector2 sizeDelta = new(100, 100);
        public Vector2 anchoredPosition;
        public Vector2 pivot = new(0.5f, 0.5f);
        private Vector3 AnchorReference
        {
            get
            {
                Rect bounds = (parent as RectTransform)?.rect ?? new Rect();
                return new Vector3(bounds.xMin + bounds.width *
                    (anchorMin.x + (anchorMax.x - anchorMin.x) * pivot.x),
                    bounds.yMin + bounds.height *
                    (anchorMin.y + (anchorMax.y - anchorMin.y) * pivot.y), 0);
            }
        }
        public override Vector3 localPosition
        {
            get => AnchorReference + anchoredPosition;
            set
            {
                Vector3 offset = value - AnchorReference;
                anchoredPosition = new Vector2(offset.x, offset.y);
            }
        }
        public void SetSizeWithCurrentAnchors(Axis axis, float size)
        {
            if (axis == Axis.Horizontal)
            {
                sizeDelta.x = size - ParentWidth * (anchorMax.x - anchorMin.x);
            }
            else
            {
                sizeDelta.y = size - ParentHeight * (anchorMax.y - anchorMin.y);
            }
        }
        public enum Axis { Horizontal, Vertical }
    }

    public struct Vector2(float x, float y)
    {
        public float x = x, y = y;
        public static Vector2 zero => new(0, 0);
        public static Vector2 one => new(1, 1);
        public static implicit operator Vector3(Vector2 value) => new(value.x, value.y, 0);
    }

    public struct Vector3(float x, float y, float z)
    {
        public float x = x, y = y, z = z;
        public static Vector3 one => new(1, 1, 1);
        public static Vector3 zero => new(0, 0, 0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    }

    public struct Rect(float x, float y, float width, float height)
    {
        public float xMin = x, yMin = y;
        public float xMax => xMin + width;
        public float yMax => yMin + height;
        public float width = width, height = height;
        public Vector2 center => new(xMin + width / 2, yMin + height / 2);
    }

    public struct Color(float r, float g, float b, float a)
    {
        public float r = r, g = g, b = b, a = a;
        public static Color clear => new(0, 0, 0, 0);
        public static Color white => new(1, 1, 1, 1);
        public static Color black => new(0, 0, 0, 1);
    }

    public readonly struct Color32(byte r, byte g, byte b, byte a)
    {
        public static implicit operator Color(Color32 color) =>
            new(color.Red / 255f, color.Green / 255f, color.Blue / 255f, color.Alpha / 255f);
        private byte Red => r;
        private byte Green => g;
        private byte Blue => b;
        private byte Alpha => a;
    }

    public sealed class CanvasGroup : Component
    {
        public float alpha = 1;
        public bool blocksRaycasts = true;
        public bool interactable = true;
    }

    public static class Mathf
    {
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Clamp01(float value) => Math.Clamp(value, 0, 1);
    }

    public static class Time
    {
        public static float unscaledDeltaTime = 0.1f;
        public static float unscaledTime;
    }

    public enum TextAnchor { UpperLeft, MiddleLeft }
    public sealed class RectOffset(int left, int right, int top, int bottom)
    {
        public int left = left, right = right, top = top, bottom = bottom;
    }
    public static class Debug
    {
        public static readonly List<string> Warnings = new();
        public static void LogWarning(string warning) => Warnings.Add(warning);
    }

    public static class RectTransformUtility
    {
        public static bool ScreenPointToLocalPointInRectangle(RectTransform rect, Vector2 pointer,
            Camera camera, out Vector2 position)
        {
            position = pointer;
            return true;
        }
    }
}

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string method) { }
    }
}

namespace UnityEngine.UI
{
    public class Graphic : Behaviour
    {
        public bool raycastTarget;
        public Color color;
        public CanvasRenderer canvasRenderer { get; } = new();
    }
    public class Image : Graphic { public Sprite sprite, overrideSprite; public bool preserveAspect; }
    public abstract class BaseMeshEffect : Behaviour { }
    public sealed class LayoutElement : Component
    {
        public bool ignoreLayout;
        public float minWidth = -1, preferredWidth = -1, flexibleWidth = -1;
        public float minHeight = -1, preferredHeight = -1, flexibleHeight = -1;
        public int layoutPriority;
    }
    public sealed class HorizontalLayoutGroup : Component
    {
        public float spacing;
        public RectOffset padding = new(0, 0, 0, 0);
        public bool childForceExpandWidth, childControlWidth;
        public TextAnchor childAlignment;
    }
    public sealed class VerticalLayoutGroup : Component
    {
        public bool childControlHeight = true;
        public bool childForceExpandHeight = true;
    }
    public sealed class ScrollRect : Component
    {
        public RectTransform viewport;
        public RectTransform content;
        public float verticalNormalizedPosition = 0.5f;
        public int StopCount;
        public void StopMovement() => StopCount++;
    }
    public sealed class RectMask2D : Behaviour { }
    public sealed class Mask : Behaviour
    {
        public bool showMaskGraphic = true;
    }
    public sealed class ContentSizeFitter : Component
    {
        public enum FitMode { Unconstrained, MinSize, PreferredSize }
        public FitMode horizontalFit, verticalFit;
    }
    public static class LayoutUtility
    {
        public static float GetMinWidth(RectTransform rect) =>
            Math.Max(0, rect.GetComponent<LayoutElement>()?.minWidth ?? 0);
        public static float GetPreferredWidth(RectTransform rect) =>
            Math.Max(GetMinWidth(rect), rect.GetComponent<LayoutElement>()?.preferredWidth ?? 0);
    }
    public static class LayoutRebuilder
    {
        public static int RebuildCount;
        public static void MarkLayoutForRebuild(RectTransform rect) => RebuildCount++;
        public static void ForceRebuildLayoutImmediate(RectTransform rect) => RebuildCount++;
    }
}

namespace UnityEngine.EventSystems
{
    public sealed class PointerEventData
    {
        public enum InputButton { Left, Right, Middle }
        public InputButton button;
        public bool eligibleForClick = true;
        public GameObject pointerDrag;
        public Vector2 position;
        public Camera pressEventCamera;
    }
    public interface IBeginDragHandler { void OnBeginDrag(PointerEventData data); }
    public interface IDragHandler { void OnDrag(PointerEventData data); }
    public interface IEndDragHandler { void OnEndDrag(PointerEventData data); }
    public interface IDropHandler { void OnDrop(PointerEventData data); }
    public interface IPointerEnterHandler { void OnPointerEnter(PointerEventData data); }
    public interface IPointerExitHandler { void OnPointerExit(PointerEventData data); }
}
