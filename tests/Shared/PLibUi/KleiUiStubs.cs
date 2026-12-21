using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// TextMeshPro and ONI UI widget stubs, including the duplicant portrait.

namespace TMPro
{
    [Flags]
    public enum FontStyles { Normal = 0, Bold = 1, Strikethrough = 64 }
    public enum TextWrappingModes { Normal, NoWrap }
    public enum TextOverflowModes { Overflow, Ellipsis }
    public enum TextAlignmentOptions { Left, Center, Right, MidlineLeft, Midline, MidlineRight }

    public class TMP_Text : Graphic
    {
        public string text = "";
        public float fontSize = ModTests.Ui.UiTypography.BodySize;
        public FontStyles fontStyle;
        public TextWrappingModes textWrappingMode;
        public TextOverflowModes overflowMode;
        public TextAlignmentOptions alignment = TextAlignmentOptions.Midline;
        public Vector4 margin;
    }

    public sealed class TMP_InputField : Behaviour
    {
        public sealed class TextEvent
        {
            private Action<string> listeners;
            public void AddListener(Action<string> listener) => listeners += listener;
            public void Invoke(string value) => listeners?.Invoke(value);
        }

        public string text = "";
        public TMP_Text textComponent;
        public RectTransform textViewport;
        public Graphic placeholder;
        public int characterLimit;
        public int selectionAnchorPosition, selectionFocusPosition;
        public bool Focused { get; private set; }
        public TextEvent onSubmit { get; } = new();
        public TextEvent onEndEdit { get; } = new();
        public TextEvent onValueChanged { get; } = new();

        public void SetTextWithoutNotify(string value)
        {
            text = value;
            textComponent.text = value;
        }

        // Simulates typing, which notifies listeners.
        public void Type(string value)
        {
            SetTextWithoutNotify(value);
            onValueChanged.Invoke(value);
        }

        public void Select() => Focused = true;
        public void ActivateInputField() => Focused = true;
    }
}

public sealed class LocText : TMP_Text { }

public class ColorStyleSetting : ScriptableObject
{
    public Color activeColor, inactiveColor, hoverColor, disabledActiveColor, disabledColor, disabledhoverColor;

    public void Init(Color color) =>
        activeColor = inactiveColor = hoverColor = disabledActiveColor = disabledColor = disabledhoverColor = color;
}

public class TextStyleSetting : ScriptableObject
{
    public int fontSize = ModTests.Ui.UiTypography.BodySize;
    public Color textColor;
    public FontStyles style;
}

public sealed class KImage : Image
{
    public enum ColorSelector { Active, Inactive, Disabled, Hover }

    public ColorStyleSetting colorStyleSetting;
    public bool Interactable = true;

    public ColorSelector ColorState
    {
        set => color = value switch
        {
            ColorSelector.Active => colorStyleSetting.activeColor,
            ColorSelector.Hover => colorStyleSetting.hoverColor,
            ColorSelector.Disabled => colorStyleSetting.disabledColor,
            _ => colorStyleSetting.inactiveColor
        };
    }

    public void ApplyColorStyleSetting()
    {
        if (colorStyleSetting != null)
            color = Interactable ? colorStyleSetting.inactiveColor : colorStyleSetting.disabledColor;
    }
}

public sealed class KButton : KMonoBehaviour
{
    public Action onClick;
    public KImage bgImage;
    public bool isInteractable = true;
    public void Click()
    {
        if (isInteractable)
            onClick?.Invoke();
    }
}

public class KScreen : KMonoBehaviour
{
    internal Action Closed;
    private bool active = true;
    public bool IsActive() => active;
    public void Deactivate()
    {
        active = false;
        gameObject.SetActive(false);
        Closed?.Invoke();
    }
}

public sealed class ToolTip : KMonoBehaviour
{
    private readonly List<(string Text, TextStyleSetting Style)> lines = new();

    public string Text;
    public void SetSimpleTooltip(string text) => Text = text;

    // Setting the text replaces every tooltip line with one in the default style.
    public string toolTip
    {
        set
        {
            Text = value;
            lines.Clear();
            AddMultiStringTooltip(value, PluginAssets.Instance.defaultTextStyleSetting);
        }
    }

    public int multiStringCount => lines.Count;
    public void AddMultiStringTooltip(string text, TextStyleSetting style) => lines.Add((text, style));
    public string GetMultiString(int index) => lines[index].Text;
    public TextStyleSetting GetStyleSetting(int index) => lines[index].Style;
}

public sealed class PluginAssets
{
    public static PluginAssets Instance { get; } = new();
    public TextStyleSetting defaultTextStyleSetting = new();
}

public interface IAssignableIdentity
{
    string GetProperName();
}

// What PLib combo boxes list.
public interface IListableOption
{
    string GetProperName();
}

public sealed class MinionAssignablesProxy : KMonoBehaviour, IAssignableIdentity
{
    public string ProperName = "";
    public GameObject Target;
    public string GetProperName() => ProperName;
    public GameObject GetTargetGameObject() => Target;
}

public sealed class CrewPortrait : KMonoBehaviour
{
    public bool useLabels = true;
    public LocText duplicantName;
    public LocText duplicantJob;
    public LocText subTitle;
    public IAssignableIdentity Identity;
    public bool JobEnabled;
    public float Alpha;

    public Graphic[] Graphics => GetComponentsInChildren<Graphic>(true);

    // Mirrors the prefab: an animated head plus name, job and subtitle labels.
    internal override void OnAttached()
    {
        Child<Image>("Head");
        duplicantName = Child<LocText>("Name");
        duplicantJob = Child<LocText>("Job");
        subTitle = Child<LocText>("Subtitle");
    }

    private T Child<T>(string name) where T : Component, new()
    {
        var child = new GameObject(name) { Parent = gameObject };
        return child.AddComponent<T>();
    }

    public void SetIdentityObject(IAssignableIdentity identity, bool jobEnabled)
    {
        Identity = identity;
        JobEnabled = jobEnabled;
    }

    public void SetAlpha(float alpha) => Alpha = alpha;
}

public static class Assets
{
    public static UIPrefabData UIPrefabs = new();

    public sealed class UIPrefabData
    {
        public TableScreenAssets TableScreenWidgets = new();
    }

    public sealed class TableScreenAssets
    {
        public GameObject MinionPortrait;
    }
}

public static class Util
{
    public static RectTransform rectTransform(GameObject go) => go.transform;

    public static T KInstantiateUI<T>(GameObject original, GameObject parent, bool forceActive)
        where T : KMonoBehaviour, new()
    {
        var clone = new GameObject(original.name)
        {
            activeSelf = forceActive || original.activeSelf,
            Parent = parent
        };
        return clone.AddComponent<T>();
    }
}
