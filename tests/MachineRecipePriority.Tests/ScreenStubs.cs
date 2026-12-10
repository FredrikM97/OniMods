namespace UnityEngine
{
    public class Component
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
        public T GetComponentInParent<T>() where T : class
        {
            for (Transform current = transform; current != null; current = current.parent)
            {
                T component = current.GetComponent<T>();
                if (component != null)
                    return component;
            }
            return null;
        }
        public T[] GetComponentsInChildren<T>(bool includeInactive) => throw new NotSupportedException();
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
    }

    public class MonoBehaviour : Behaviour
    {
        protected static GameObject Instantiate(GameObject source, Transform parent, bool worldPositionStays) =>
            throw new NotSupportedException();
        protected static void Destroy(GameObject target) => throw new NotSupportedException();
    }

    public class Transform : Component
    {
        private readonly List<Transform> children = new();
        public Transform parent { get; private set; }
        public Vector3 localPosition;
        public Vector3 localScale = Vector3.one;
        public Vector3 lossyScale => localScale;
        public object localRotation;
        public void SetParent(Transform value, bool worldPositionStays)
        {
            parent?.children.Remove(this);
            parent = value;
            parent?.children.Add(this);
        }
        public int GetSiblingIndex() => parent.children.IndexOf(this);
        public void SetSiblingIndex(int index)
        {
            parent.children.Remove(this);
            parent.children.Insert(Math.Min(index, parent.children.Count), this);
        }
        public void SetAsLastSibling() => SetSiblingIndex(parent.children.Count - 1);
        public Vector3 TransformPoint(Vector2 point) => (Vector3)point + localPosition;
        public Vector3 InverseTransformPoint(Vector3 point) => point - localPosition;
    }

    public sealed class RectTransform : Transform
    {
        public Vector2 anchorMin, anchorMax, pivot, sizeDelta, offsetMin, offsetMax;
        public Vector3 anchoredPosition3D;
        public Rect rect;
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
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b);
        public static implicit operator Vector2(Vector3 value) => new(value.x, value.y);
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public static Vector4 zero => default;
        public static Vector4 operator /(Vector4 a, float b) =>
            new() { x = a.x / b, y = a.y / b, z = a.z / b, w = a.w / b };
    }

    public struct Rect
    {
        public float width, height, yMin, yMax;
        public Vector2 center;
        public Vector2 size => new(width, height);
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

    public static class Mathf
    {
        public static float Abs(float value) => Math.Abs(value);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
    }

    public sealed class Camera { }
    public sealed class Canvas : Behaviour { public Canvas rootCanvas => this; }
    public sealed class CanvasGroup : Behaviour { public float alpha; public bool interactable, blocksRaycasts; }
    public sealed class CanvasRenderer : Component
    {
        public Color GetColor() => throw new NotSupportedException();
        public void SetColor(Color value) => throw new NotSupportedException();
    }
    public sealed class Sprite { public Vector4 border; }
    public struct Color { public static Color white => default; }
    public static class Time { public static float unscaledDeltaTime => throw new NotSupportedException(); }
    public static class Debug { public static void LogWarning(string message) => throw new InvalidOperationException(message); }
}

namespace UnityEngine.EventSystems
{
    public interface IBeginDragHandler { void OnBeginDrag(PointerEventData eventData); }
    public interface IDragHandler { void OnDrag(PointerEventData eventData); }
    public interface IEndDragHandler { void OnEndDrag(PointerEventData eventData); }
    public sealed class PointerEventData
    {
        public enum InputButton { Left, Right, Middle }
        public InputButton button;
        public bool eligibleForClick;
        public UnityEngine.Vector2 position;
        public UnityEngine.Camera pressEventCamera;
    }
}

namespace UnityEngine.UI
{
    public class Graphic : Behaviour
    {
        public bool raycastTarget;
        public Color color;
        public CanvasRenderer canvasRenderer;
    }
    public sealed class Image : Graphic
    {
        public enum Type { Simple, Sliced, Tiled }
        public Type type;
        public Sprite sprite, overrideSprite;
        public float pixelsPerUnit, pixelsPerUnitMultiplier;
        public RectTransform rectTransform => (RectTransform)transform;
    }
    public sealed class BaseMeshEffect : Behaviour { }
    public sealed class Mask : Behaviour { }
    public sealed class RectMask2D : Behaviour { }
    public sealed class GridLayoutGroup : Behaviour { }
    public sealed class LayoutElement : Behaviour { public bool ignoreLayout; }
    public static class LayoutRebuilder
    {
        public static void ForceRebuildLayoutImmediate(RectTransform rect) { }
    }
    public sealed class ScrollRect : Behaviour
    {
        public RectTransform viewport, content;
        public float verticalNormalizedPosition;
        public void StopMovement() => throw new NotSupportedException();
        public void OnBeginDrag(EventSystems.PointerEventData data) => throw new NotSupportedException();
        public void OnDrag(EventSystems.PointerEventData data) => throw new NotSupportedException();
        public void OnEndDrag(EventSystems.PointerEventData data) => throw new NotSupportedException();
    }
}

public sealed class KToggle : UnityEngine.Behaviour
{
    public UnityEngine.UI.Image bgImage;
    public UnityEngine.UI.Graphic targetGraphic;
}

public sealed class KButton : UnityEngine.Behaviour { public UnityEngine.UI.Image bgImage; }

public sealed class HierarchyReferences : UnityEngine.Behaviour
{
    public bool HasReference(string name) => throw new NotSupportedException();
    public T TryGetReference<T>(string name) => throw new NotSupportedException();
}
