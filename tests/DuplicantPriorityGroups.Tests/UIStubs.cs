using UnityEngine;
using UnityEngine.UI;

namespace UnityEngine
{
    public enum KeyCode { Escape }

    public static class Input
    {
        public static bool GetKeyDown(KeyCode key) => false;
    }
}

namespace TMPro
{
    public enum TextOverflowModes { Overflow, Ellipsis }
    public enum TextWrappingModes { Normal, NoWrap }
    public enum TextAlignmentOptions { MidlineLeft }
    public sealed class TMP_Text : Component
    {
        public string text;
        public Color color;
        public float fontSize;
        public TextAlignmentOptions alignment;
        public TextWrappingModes textWrappingMode;
        public bool richText = true;
        public TextOverflowModes overflowMode;
    }
    public sealed class TMP_InputField : Component
    {
        public sealed class TextEvent
        {
            private System.Action<string> listeners;
            public void AddListener(System.Action<string> listener) => listeners += listener;
            public void Invoke(string value) => listeners?.Invoke(value);
        }

        public string text;
        public int characterLimit;
        public System.Action<string> Changed;
        public TextEvent onSubmit { get; } = new();
        public TextEvent onEndEdit { get; } = new();
        public TextEvent onValueChanged { get; } = new();
        public int selectionAnchorPosition, selectionFocusPosition;
        public void SetText(string value)
        {
            text = value;
            Changed?.Invoke(value);
            onValueChanged.Invoke(value);
        }
        public void Select() { }
        public void ActivateInputField() { }
    }
}

namespace PeterHan.PLib.UI
{
    public sealed class RelativeLayoutGroup : Component
    {
        internal readonly Dictionary<GameObject, float> LeftEdges = new();
        internal readonly Dictionary<GameObject, float> RightEdges = new();
        public RelativeLayoutGroup SetLeftEdge(GameObject child, float fraction)
        {
            LeftEdges[child] = fraction;
            return this;
        }
        public RelativeLayoutGroup SetRightEdge(GameObject child, float fraction)
        {
            RightEdges[child] = fraction;
            return this;
        }
    }
    public enum PanelDirection { Horizontal, Vertical }
    // Test-only record of PLib layout settings, so UI previews can lay out what the mod builds.
    public sealed class PLibLayout : Component
    {
        public PanelDirection Direction;
        public int Spacing;
        public RectOffset Margin;
        public Color BackColor;
        public Vector2 FlexSize;
        public bool Centered;
        internal void Set(PanelDirection direction, int spacing, RectOffset margin, Color back, Vector2 flex,
            bool centered)
        {
            Direction = direction;
            Spacing = spacing;
            Margin = margin;
            BackColor = back;
            FlexSize = flex;
            Centered = centered;
        }
    }
    public abstract class PComponent
    {
        protected readonly string Name;
        protected event System.Action<GameObject> Realized;
        public Vector2 FlexSize { get; set; }
        public RectOffset Margin { get; set; }
        public bool DynamicSize { get; set; }
        protected PComponent(string name) => Name = name;
        public abstract GameObject Build();
        protected GameObject Realize(GameObject go)
        {
            Realized?.Invoke(go);
            return go;
        }
    }
    public sealed class PPanel(string name) : PComponent(name)
    {
        public PanelDirection Direction { get; set; }
        public TextAnchor Alignment { get; set; }
        public int Spacing { get; set; }
        public Color BackColor { get; set; }
        private readonly List<PComponent> children = new();
        public PPanel AddChild(PComponent child)
        {
            children.Add(child);
            return this;
        }
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            go.AddComponent<PLibLayout>().Set(Direction, Spacing, Margin, BackColor, FlexSize, false);
            foreach (PComponent child in children)
                child.Build().transform.SetParent(go.transform, false);
            return Realize(go);
        }
    }
    public sealed class PButton(string name) : PComponent(name)
    {
        public string Text { get; set; }
        public string ToolTip { get; set; }
        public System.Action<GameObject> OnClick { get; set; }
        public Sprite Sprite { get; set; }
        public Vector2 SpriteSize { get; set; }
        public Color SpriteTint { get; set; }
        public ColorStyleSetting Color { get; set; }
        public TextStyleSetting TextStyle { get; set; }
        public TextAnchor TextAlignment { get; set; }
        public PButton SetKleiBlueStyle()
        {
            Color = PUITuning.Colors.ButtonBlueStyle;
            TextStyle = PUITuning.Fonts.UILightStyle;
            return this;
        }
        public PButton AddOnRealize(System.Action<GameObject> callback)
        {
            Realized += callback;
            return this;
        }
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            go.AddComponent<PLibLayout>().Set(PanelDirection.Horizontal, 0, Margin, default, FlexSize, true);
            RelativeLayoutGroup layout = go.AddComponent<RelativeLayoutGroup>();
            KButton button = go.AddComponent<KButton>();
            button.onClick = () => OnClick?.Invoke(go);
            GameObject contents = go;
            if (Sprite != null)
            {
                contents = new GameObject("AlignmentWrapper");
                contents.transform.SetParent(go.transform, false);
                contents.AddComponent<RelativeLayoutGroup>();
            }
            GameObject label = null;
            if (Text != null)
            {
                label = new GameObject("Text");
                label.transform.SetParent(contents.transform, false);
                label.AddComponent<TMPro.TMP_Text>().text = Text;
                label.GetComponent<TMPro.TMP_Text>().color = TextStyle?.textColor ?? default;
                label.GetComponent<TMPro.TMP_Text>().fontSize = TextStyle?.fontSize ?? 0;
            }
            var icon = new GameObject("Icon");
            icon.transform.SetParent(contents.transform, false);
            button.fgImage = icon.AddComponent<Image>();
            button.fgImage.sprite = Sprite;
            button.fgImage.color = SpriteTint;
            if (Sprite != null)
            {
                LayoutElement iconSize = icon.AddComponent<LayoutElement>();
                iconSize.minWidth = iconSize.preferredWidth = SpriteSize.x;
                iconSize.minHeight = iconSize.preferredHeight = SpriteSize.y;
            }
            Image background = go.AddComponent<Image>();
            background.color = Color?.inactiveColor ?? default;
            GameObject target = contents == go ? label ?? icon : contents;
            layout.SetLeftEdge(target, 0.5f).SetRightEdge(target, 0.5f);
            go.AddComponent<ToolTip>().Text = ToolTip;
            return Realize(go);
        }
    }
    public sealed class PLabel(string name) : PComponent(name)
    {
        public string Text { get; set; }
        public TextStyleSetting TextStyle { get; set; }
        public Color BackColor { get; set; }
        public PLabel AddOnRealize(System.Action<GameObject> callback)
        {
            Realized += callback;
            return this;
        }
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            TMPro.TMP_Text label = go.AddComponent<TMPro.TMP_Text>();
            label.text = Text;
            label.fontSize = TextStyle?.fontSize ?? 0;
            return Realize(go);
        }
    }
    public sealed class PTextField(string name) : PComponent(name)
    {
        public string Text { get; set; }
        public string PlaceholderText { get; set; }
        public int MaxLength { get; set; }
        public float MinWidth { get; set; }
        public System.Action<GameObject, string> OnTextChanged { get; set; }
        public PTextField SetKleiBlueStyle() => this;
        public PTextField AddOnRealize(System.Action<GameObject> callback)
        {
            Realized += callback;
            return this;
        }
        public static string GetText(GameObject field) => field.GetComponent<TMPro.TMP_InputField>().text;
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            TMPro.TMP_InputField input = go.AddComponent<TMPro.TMP_InputField>();
            input.text = Text;
            input.characterLimit = MaxLength;
            input.Changed = value => OnTextChanged?.Invoke(go, value);
            return Realize(go);
        }
    }
    public sealed class PScrollPane(string name) : PComponent(name)
    {
        public PComponent Child { get; set; }
        public bool ScrollVertical { get; set; }
        public int TrackSize { get; set; }
        public PScrollPane AddOnRealize(System.Action<GameObject> callback)
        {
            Realized += callback;
            return this;
        }
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            ScrollRect scroll = go.AddComponent<ScrollRect>();
            scroll.viewport = go.transform;
            GameObject contents = Child.Build();
            contents.transform.SetParent(go.transform, false);
            scroll.content = contents.transform;
            return Realize(go);
        }
    }
    public sealed class PDialog(string name) : PComponent(name)
    {
        private readonly List<(string Key, string Text, ColorStyleSetting Color, TextStyleSetting TextStyle)> buttons = new();
        public static GameObject Active;
        public static GameObject Root = new("Dialogs");
        public string Title { get; set; }
        public GameObject Parent { get; set; }
        public Vector2 Size { get; set; }
        public Vector2 MaxSize { get; set; }
        public bool Draggable { get; set; }
        public System.Action<string> DialogClosed { get; set; }
        public PPanel Body { get; } = new("Body");
        public static GameObject GetParentObject() => Root;
        public void AddButton(string key, string text, string tooltip, ColorStyleSetting color, TextStyleSetting textStyle) =>
            buttons.Add((key, text, color, textStyle));
        public void AddOnRealize(System.Action<GameObject> callback) => Realized += callback;
        public void Show() => Active = Build();
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            go.transform.SetParent(Parent.transform, false);
            Body.Build().transform.SetParent(go.transform, false);
            void Close(string key)
            {
                Active = null;
                UnityEngine.Object.Destroy(go);
                DialogClosed?.Invoke(key);
            }
            go.AddComponent<KScreen>().Closed = () => Close("close");
            for (int i = 0; i < buttons.Count; i++)
            {
                var button = buttons[i];
                new PButton(button.Key)
                {
                    Text = button.Text,
                    Color = button.Color ?? (i == buttons.Count - 1
                        ? PUITuning.Colors.ButtonPinkStyle : PUITuning.Colors.ButtonBlueStyle),
                    TextStyle = button.TextStyle,
                    OnClick = _ => Close(button.Key)
                }.Build().transform.SetParent(go.transform, false);
            }
            return Realize(go);
        }
    }
    public static class PUITuning
    {
        public static class Fonts
        {
            public static TextStyleSetting TextDarkStyle = new() { textColor = Color.black };
            public static TextStyleSetting UILightStyle = new() { textColor = Color.white };
        }
        public static class Images
        {
            // The game sprites PLib loads for these images.
            public static Sprite Arrow = new() { name = "game_speed_play" };
            public static Sprite Close = new() { name = "cancel" };
        }
        public static class Colors
        {
            public static Color SelectionBackground = Color.clear;
            public static ColorStyleSetting ButtonBlueStyle = new() { inactiveColor = new Color(0.24f, 0.26f, 0.34f, 1) };
            public static ColorStyleSetting ButtonPinkStyle = new() { inactiveColor = new Color(135f / 255f, 0.2724914f, 0.4009516f, 1) };
        }
    }
    public static class PUIUtils
    {
        public static TextStyleSetting DeriveStyle(this TextStyleSetting root, int size = 0, Color? newColor = null) =>
            new() { textColor = newColor ?? root.textColor, fontSize = size };
    }
}

public class ColorStyleSetting : ScriptableObject
{
    public Color activeColor, inactiveColor, disabledColor, disabledActiveColor, hoverColor, disabledhoverColor;
}
public class KImage : UnityEngine.UI.Image
{
    public enum ColorSelector { Active, Inactive, Disabled }
    public ColorStyleSetting colorStyleSetting;
    public ColorSelector ColorState
    {
        set
        {
            if (colorStyleSetting != null && value == ColorSelector.Inactive)
                color = colorStyleSetting.inactiveColor;
        }
    }
}
public class TextStyleSetting : ScriptableObject
{
    public int fontSize;
    public Color textColor;
}
