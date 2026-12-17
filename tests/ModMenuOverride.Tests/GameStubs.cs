global using Xunit;
using System.Reflection;

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class HarmonyPatch : Attribute
    {
        internal HarmonyPatch(Type type, string method)
        {
        }
    }

    public sealed class Harmony
    {
        internal static bool PatchesApplied;
    }

    internal static class AccessTools
    {
        internal static FieldInfo Field(Type type, string name)
        {
            return type.GetField(name, BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic);
        }

        internal static MethodInfo Method(Type type, string name)
        {
            return type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }
    }
}

namespace KMod
{
    [Flags]
    public enum Content
    {
        DLL = 1,
        Strings = 2
    }

    public class UserMod2
    {
        public Mod mod;

        public virtual void OnLoad(HarmonyLib.Harmony harmony)
        {
            HarmonyLib.Harmony.PatchesApplied = true;
        }
    }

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
        public string description;
        public Content loaded_content;
        public Action OnLoad;
        public bool IsLocal { get; set; }
        public bool IsDev { get; set; }
        public bool EnabledForActiveDlc { get; set; } = true;

        public bool IsEnabledForActiveDlc()
        {
            bool result = EnabledForActiveDlc;
            if (HarmonyLib.Harmony.PatchesApplied)
                ModMenuOverride.EnabledModPatch.Postfix(this, ref result);
            return result;
        }

        public void Load(Content content)
        {
            content &= ~loaded_content;
            if ((content & Content.DLL) != 0)
                OnLoad?.Invoke();
            loaded_content |= content;
        }
    }

    public sealed class Manager
    {
        public System.Collections.Generic.List<Mod> mods;
        internal readonly List<Mod> LoadErrors = new();
        internal static readonly List<(string Title, string Text, Action Confirm)> Dialogs = new();
        internal bool SaveSucceeds = true;
        internal List<Mod> SavedOrder;

        public void Load(Content content)
        {
            foreach (Mod mod in mods)
            {
                if (mod.IsEnabledForActiveDlc())
                    mod.Load(content);
            }
            foreach (Mod mod in mods)
            {
                if (mod.IsEnabledForActiveDlc() && (mod.loaded_content & content) != content)
                    LoadErrors.Add(mod);
            }
        }

        public static void Dialog(UnityEngine.GameObject parent, string title = null,
            string text = null, string confirm_text = null, Action on_confirm = null,
            string cancel_text = null)
        {
            Dialogs.Add((title, text, on_confirm));
        }

        public void Reinsert(int source_index, int target_index, bool move_to_end, object caller)
        {
            Mod item = mods[source_index];
            mods.RemoveAt(source_index);
            if (source_index > target_index)
                target_index++;
            mods.Insert(target_index, item);
        }

        public bool Save()
        {
            if (SaveSucceeds)
                SavedOrder = new List<Mod>(mods);
            return SaveSucceeds;
        }
    }
}

namespace PeterHan.PLib.Core
{
    public static class PUtil
    {
        public static void InitLibrary(bool log)
        {
        }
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
        private readonly List<IUIComponent> children = new();

        public PPanel(string name)
        {
        }

        public PanelDirection Direction { get; set; }
        public UnityEngine.UI.TextAnchor Alignment { get; set; }
        public int Spacing { get; set; }
        public UnityEngine.Vector2 FlexSize { get; set; }
        public UnityEngine.Color BackColor { get; set; }
        public UnityEngine.RectOffset Margin { get; set; }

        public PPanel AddChild(IUIComponent child)
        {
            children.Add(child);
            return this;
        }

        public UnityEngine.GameObject Build()
        {
            var panel = new UnityEngine.GameObject();
            foreach (PButton child in children)
                child.Build().transform.SetParent(panel.transform, false);
            return panel;
        }
    }

    public delegate void OnButtonPressed(UnityEngine.GameObject source);

    public sealed class PButton : IUIComponent
    {
        private PUIDelegates.OnRealize onRealize;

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
            this.onRealize += onRealize;
            return this;
        }

        public UnityEngine.GameObject Build()
        {
            var go = new UnityEngine.GameObject
            {
                KButtonComponent = new KButton { bgImage = new KImage() },
                LocTextComponent = new LocText()
            };
            OnButtonPressed callback = OnClick;
            go.KButtonComponent.onClick += () => callback?.Invoke(go);
            onRealize?.Invoke(go);
            return go;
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
            public static UnityEngine.Color SelectionForeground => UnityEngine.Color.black;
            public static UnityEngine.Color SelectionBackground => UnityEngine.Color.blue;
            public static ColorStyleSetting ButtonBlueStyle { get; } = new()
            {
                inactiveColor = UnityEngine.Color.black,
                hoverColor = UnityEngine.Color.grey
            };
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

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new()
        {
            return new T();
        }
    }

    public static class Debug
    {
        internal static readonly List<string> Warnings = new();
        internal static readonly List<string> Errors = new();

        public static void LogWarning(string message) => Warnings.Add(message);
        public static void LogError(string message) => Errors.Add(message);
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
        private int value { get; set; }
        public static Color white => new() { value = 1 };
        public static Color blue => new() { value = 2 };
        public static Color black => new() { value = 3 };
        public static Color clear => new() { value = 4 };
        public static Color grey => new() { value = 5 };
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
        public GameObject gameObject;
        internal readonly List<Transform> Children = new();

        public T GetComponent<T>() => gameObject.GetComponent<T>();

        public void SetParent(Transform parent, bool worldPositionStays)
        {
            this.parent?.Children.Remove(this);
            this.parent = parent;
            parent?.Children.Add(this);
        }

        public void SetSiblingIndex(int index)
        {
            if (parent == null)
                return;
            parent.Children.Remove(this);
            parent.Children.Insert(index, this);
        }
    }

    public sealed class GameObject : Object
    {
        public Transform transform;
        public bool activeSelf = true;
        public KButton KButtonComponent;
        public LocText LocTextComponent;
        private readonly Dictionary<Type, object> components = new();

        public GameObject()
        {
            transform = new Transform { gameObject = this };
        }

        public T AddComponent<T>() where T : new()
        {
            var component = new T();
            components.Add(typeof(T), component);
            return component;
        }

        public T GetComponent<T>()
        {
            if (typeof(T) == typeof(KButton))
                return (T)(object)KButtonComponent;
            if (components.TryGetValue(typeof(T), out object component))
                return (T)component;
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

    public sealed class Canvas
    {
    }
}

public sealed class KButton
{
    public System.Action onClick;
    public KImage bgImage;
}

public sealed class KImage
{
    public enum ColorSelector
    {
        Active,
        Inactive,
        Hover
    }

    public UnityEngine.GameObject gameObject = new();
    public bool enabled = true;
    public bool raycastTarget;
    public UnityEngine.Color color;
    public object sprite = new();
    public UnityEngine.UI.Image.Type type;
    public ColorStyleSetting colorStyleSetting;
    public ColorSelector ColorState
    {
        set
        {
            color = value switch
            {
                ColorSelector.Active => colorStyleSetting.activeColor,
                ColorSelector.Hover => colorStyleSetting.hoverColor,
                _ => colorStyleSetting.inactiveColor
            };
        }
    }
}

public sealed class ColorStyleSetting : UnityEngine.ScriptableObject
{
    public UnityEngine.Color activeColor;
    public UnityEngine.Color inactiveColor;
    public UnityEngine.Color hoverColor;

    public void Init(UnityEngine.Color color)
    {
        activeColor = inactiveColor = hoverColor = color;
    }
}

public sealed class LocText
{
    public string text;
    public TMPro.FontStyles fontStyle;
    public UnityEngine.Color color;
    public bool raycastTarget = true;
}

namespace TMPro
{
    [Flags]
    public enum FontStyles
    {
        Normal = 0,
        Bold = 1,
        Strikethrough = 64
    }
}

public sealed class ToolTip
{
    private readonly List<string> strings = new();
    private readonly List<TextStyleSetting> styles = new();

    public string toolTip
    {
        set
        {
            strings.Clear();
            styles.Clear();
            AddMultiStringTooltip(value, PluginAssets.Instance.defaultTextStyleSetting);
        }
    }

    public int multiStringCount => strings.Count;

    public void AddMultiStringTooltip(string text, TextStyleSetting style)
    {
        strings.Add(text);
        styles.Add(style);
    }

    public string GetMultiString(int index) => strings[index];
    public TextStyleSetting GetStyleSetting(int index) => styles[index];
}

public sealed class TextStyleSetting
{
}

public sealed class PluginAssets
{
    public static PluginAssets Instance { get; } = new();
    public TextStyleSetting defaultTextStyleSetting = new();
}

public sealed class HierarchyReferences
{
    internal readonly Dictionary<string, object> References = new();

    public T GetReference<T>(string name) => (T)References[name];
}

namespace UnityEngine.UI
{
    public sealed class GraphicRaycaster
    {
    }

    public class Image
    {
        public enum Type
        {
            Simple
        }
    }

    public enum TextAnchor
    {
        MiddleCenter
    }
}

public sealed class ModsScreen
{
    internal struct DisplayedMod
    {
        public UnityEngine.Transform rect_transform;
        public int mod_index;
    }

    private readonly List<DisplayedMod> displayedMods = new();
    internal UnityEngine.Transform entryParent;
    internal int BuildCount;
    internal int ToggleAllUpdateCount;
    internal readonly List<KMod.Mod> DisplayedMods = new();
    internal readonly List<HierarchyReferences> DisplayedRows = new();
    internal bool AnyDisplayedModDisabled;

    private void RebuildDisplay(object change_source)
    {
        if (change_source != this)
            BuildDisplay();
    }

    private void BuildDisplay()
    {
        BuildCount++;
        DisplayedMods.Clear();
        DisplayedRows.Clear();
        displayedMods.Clear();
        if (Global.Instance?.modManager?.mods == null)
            return;
        for (int index = 0; index < Global.Instance.modManager.mods.Count; index++)
        {
            KMod.Mod mod = Global.Instance.modManager.mods[index];
            bool visible = true;
            ModMenuOverride.ModMenuTabs.FilterResult(mod, ref visible);
            if (visible)
            {
                DisplayedMods.Add(mod);
                var row = new UnityEngine.GameObject();
                var references = row.AddComponent<HierarchyReferences>();
                references.References["Title"] = new LocText
                {
                    text = mod.title,
                    fontStyle = TMPro.FontStyles.Bold
                };
                references.References["Description"] = new ToolTip { toolTip = mod.description };
                DisplayedRows.Add(references);
                displayedMods.Add(new DisplayedMod
                {
                    rect_transform = row.transform,
                    mod_index = index
                });
            }
        }
        ModMenuOverride.BuildDisplayPatch.Postfix(this, displayedMods);
    }

    private void UpdateToggleAllButton()
    {
        ToggleAllUpdateCount++;
        AnyDisplayedModDisabled = DisplayedMods.Any(mod => !mod.IsEnabledForActiveDlc());
    }
}

public sealed class MainMenu
{
    public UnityEngine.GameObject gameObject = new();
}

public sealed class App
{
    public static App instance = new();
    internal int RestartCount;

    public void Restart() => RestartCount++;
}

public sealed class Global
{
    public static Global Instance { get; set; }
    public KMod.Manager modManager;
}
