global using Xunit;
using System.Reflection;

namespace HarmonyLib
{
    internal static class AccessTools
    {
        internal static FieldInfo Field(Type type, string name)
        {
            return type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }

        internal static MethodInfo Method(Type type, string name)
        {
            return type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }
    }
}

namespace KMod
{
    public struct Label
    {
        public enum DistributionPlatform
        {
            Local,
            Steam,
            Epic,
            Rail,
            Dev
        }

        public DistributionPlatform distribution_platform;
    }

    public sealed class Mod
    {
        public Label label;
        public bool enabled;
        public bool is_subscribed;
        public string staticID;
        public string title;
        public bool IsLocal { get; set; }
        public bool IsDev { get; set; }
        public bool EnabledForActiveDlc { get; set; } = true;

        public bool IsEnabledForActiveDlc()
        {
            return EnabledForActiveDlc;
        }
    }

    public sealed class Manager
    {
        public System.Collections.Generic.List<Mod> mods;
    }
}

namespace PeterHan.PLib.UI
{
    public interface IUIComponent
    {
    }

    public enum PanelDirection
    {
        Horizontal,
        Vertical
    }

    public sealed class PPanel : IUIComponent
    {
        public PPanel(string name)
        {
        }

        public PanelDirection Direction { get; set; }
        public UnityEngine.UI.TextAnchor Alignment { get; set; }
        public int Spacing { get; set; }
        public UnityEngine.Vector2 FlexSize { get; set; }
        public UnityEngine.Color BackColor { get; set; }

        public PPanel AddChild(IUIComponent child)
        {
            return this;
        }

        public UnityEngine.GameObject Build()
        {
            return new UnityEngine.GameObject();
        }
    }

    public delegate void OnButtonPressed(UnityEngine.GameObject source);

    public sealed class PButton : IUIComponent
    {
        public PButton(string name)
        {
        }

        public string Text { get; set; }
        public string ToolTip { get; set; }
        public bool DynamicSize { get; set; }
        public UnityEngine.Vector2 FlexSize { get; set; }
        public UnityEngine.RectOffset Margin { get; set; }
        public OnButtonPressed OnClick;

        public PButton AddOnRealize(PUIDelegates.OnRealize onRealize)
        {
            return this;
        }

        public PButton SetKleiBlueStyle()
        {
            return this;
        }

        public PButton SetKleiPinkStyle()
        {
            return this;
        }

    }

    public sealed class PUIDelegates
    {
        public delegate void OnRealize(UnityEngine.GameObject source);
    }

    public static class PUITuning
    {
        public static class Colors
        {
            public static UnityEngine.Color DialogDarkBackground => UnityEngine.Color.black;
            public static UnityEngine.Color SelectionForeground => UnityEngine.Color.blue;
            public static UnityEngine.Color SelectionBackground => UnityEngine.Color.blue;
        }
    }
}

namespace UnityEngine
{
    public class Object
    {
        public static void Destroy(Object target)
        {
        }
    }

    public struct Vector2
    {
        public float x;
        public float y;

        public Vector2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }

        public static Vector2 one => new(1, 1);
        public static Vector2 zero => new(0, 0);
    }

    public struct Color
    {
        public static Color white => new();
        public static Color blue => new();
        public static Color black => new();
        public static Color clear => new();
    }

    public sealed class RectOffset
    {
        public RectOffset(int left, int right, int top, int bottom)
        {
        }
    }

    public sealed class Transform
    {
        public Transform parent;

        public void SetParent(Transform parent, bool worldPositionStays)
        {
            this.parent = parent;
        }

        public void SetSiblingIndex(int index)
        {
        }
    }

    public sealed class GameObject : Object
    {
        public Transform transform = new();
        public bool activeSelf = true;
        public KButton KButtonComponent;
        public LocText LocTextComponent;

        public T GetComponent<T>()
        {
            if (typeof(T) == typeof(KButton))
                return (T)(object)KButtonComponent;
            return default;
        }

        public T GetComponentInChildren<T>()
        {
            if (typeof(T) == typeof(LocText))
                return (T)(object)LocTextComponent;
            return default;
        }

        public void SetActive(bool active)
        {
            activeSelf = active;
        }
    }
}

public sealed class KButton
{
    public System.Action onClick;
    public KImage bgImage;
}

public sealed class KImage
{
    public UnityEngine.GameObject gameObject = new();
    public bool enabled = true;
    public bool raycastTarget;
    public UnityEngine.Color color;
    public object sprite = new();
}

public sealed class LocText
{
    public UnityEngine.Color color;
    public bool raycastTarget = true;
}

namespace UnityEngine.UI
{
    public enum TextAnchor
    {
        MiddleCenter
    }
}

public sealed class ModsScreen
{
    public UnityEngine.Transform entryParent;
}

public sealed class Global
{
    public static Global Instance { get; set; }
    public KMod.Manager modManager;
}
