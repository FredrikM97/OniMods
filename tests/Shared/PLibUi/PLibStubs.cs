using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// PLib UI builders. They create the same object tree, sizes and colours as PLib 4.26, so tests and
// UI previews see what the game builds.

namespace PeterHan.PLib.UI
{
    public enum PanelDirection { Horizontal, Vertical }

    public static class PUIDelegates
    {
        public delegate void OnRealize(GameObject realized);
        public delegate void OnButtonPressed(GameObject source);
        public delegate void OnDialogClosed(string option);
        public delegate void OnTextChanged(GameObject source, string text);
        public delegate void OnDropdownChanged<T>(GameObject source, T choice) where T : class;
    }

    public sealed class BoxLayoutGroup : Behaviour
    {
        public PanelDirection Direction;
        public TextAnchor Alignment;
        public int Spacing;
        public RectOffset Margin;
        public Vector2 FlexSize;
    }

    // PLib's single-child layout used by labels and buttons: margins around a text or image child.
    public sealed class RelativeLayoutGroup : Behaviour
    {
        public RectOffset Margin;
        public Vector2 FlexSize;
        public TextAnchor Alignment;
    }

    public sealed class PScrollPaneLayout : Behaviour
    {
        public Vector2 FlexSize;
        public int TrackSize;
    }

    // Marks a dialog's grid: title and close button, then the body, then the button row.
    public sealed class PGridLayoutGroup : Behaviour
    {
        public GameObject Title, Close, Body, Buttons;
        public Vector2 Size, MaxSize;
    }

    public static class PUITuning
    {
        public static class Colors
        {
            public static readonly Color Transparent = new(1, 1, 1, 0);
            public static readonly Color BackgroundLight = Color.white;
            public static readonly Color DialogDarkBackground = new Color32(48, 52, 67, 255);
            public static readonly Color SelectionBackground = new Color32(189, 218, 255, 255);
            public static readonly Color SelectionForeground = new Color32(0, 0, 0, 255);
            public static readonly ColorStyleSetting ButtonPinkStyle = new()
            {
                activeColor = new Color(27f / 34f, 0.4496107f, 0.6242238f),
                inactiveColor = new Color(135f / 255f, 0.2724914f, 0.4009516f),
                disabledColor = new Color(0.4156863f, 105f / 255f, 0.4f),
                disabledActiveColor = Transparent,
                hoverColor = new Color(0.6176471f, 0.3315311f, 0.4745891f),
                disabledhoverColor = new Color(0.5f, 0.5f, 0.5f)
            };
            public static readonly ColorStyleSetting ButtonBlueStyle = new()
            {
                activeColor = new Color(0.5033521f, 0.5444419f, 95f / 136f),
                inactiveColor = new Color(0.2431373f, 67f / 255f, 0.3411765f),
                disabledColor = new Color(0.4156863f, 105f / 255f, 0.4f),
                disabledActiveColor = new Color(0.625f, 0.6158088f, 150f / 255f),
                hoverColor = new Color(0.3461289f, 0.3739619f, 33f / 68f),
                disabledhoverColor = new Color(0.5f, 0.4898898f, 0.4595588f)
            };
        }

        public static class Fonts
        {
            public static readonly TextStyleSetting TextDarkStyle = new() { textColor = Color.black };
            public static readonly TextStyleSetting TextLightStyle = new() { textColor = Color.white };
            public static readonly TextStyleSetting UIDarkStyle = new() { textColor = Color.black };
            public static readonly TextStyleSetting UILightStyle = new() { textColor = Color.white };
        }
    }

    public abstract class PComponent(string name)
    {
        public string Name { get; } = name;
        public Vector2 FlexSize { get; set; }
        public RectOffset Margin { get; set; }
        public bool DynamicSize { get; set; }
        public string ToolTip { get; set; } = "";
        protected event PUIDelegates.OnRealize OnRealize;

        public abstract GameObject Build();

        protected GameObject Realize(GameObject go)
        {
            if (!string.IsNullOrEmpty(ToolTip))
                go.AddComponent<global::ToolTip>().Text = ToolTip;
            OnRealize?.Invoke(go);
            return go;
        }

        protected void AddRealize(PUIDelegates.OnRealize callback) => OnRealize += callback;

        internal static void AddBackground(GameObject go, Color color)
        {
            if (color.a > 0)
                go.AddComponent<Image>().color = color;
        }

        internal static GameObject AddText(GameObject parent, string name, TextStyleSetting style, string text)
        {
            var child = new GameObject(name) { Parent = parent };
            LocText label = child.AddComponent<LocText>();
            label.text = text ?? "";
            label.fontSize = style.fontSize;
            label.color = style.textColor;
            label.fontStyle = style.style;
            return child;
        }

        // PLib places label and button text at its preferred width, pinned to the alignment's edge.
        internal static void Place(GameObject text, TextAnchor alignment)
        {
            int column = (int)alignment % 3, row = (int)alignment / 3;
            RectTransform rect = text.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(column / 2f, 1 - row / 2f);
        }

        internal static void Stretch(GameObject go, float inset)
        {
            RectTransform rect = go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }

    public sealed class PPanel(string name) : PComponent(name ?? "Panel")
    {
        private readonly List<PComponent> children = new();
        public PanelDirection Direction { get; set; } = PanelDirection.Vertical;
        public TextAnchor Alignment { get; set; } = TextAnchor.MiddleCenter;
        public int Spacing { get; set; }
        public Color BackColor { get; set; } = PUITuning.Colors.Transparent;

        public PPanel AddChild(PComponent child)
        {
            children.Add(child);
            return this;
        }

        public PPanel AddOnRealize(PUIDelegates.OnRealize callback)
        {
            AddRealize(callback);
            return this;
        }

        public PPanel SetKleiPinkColor()
        {
            BackColor = PUITuning.Colors.ButtonPinkStyle.inactiveColor;
            return this;
        }

        public override GameObject Build()
        {
            var go = new GameObject(Name);
            AddBackground(go, BackColor);
            foreach (PComponent child in children)
                child.Build().Parent = go;
            BoxLayoutGroup layout = go.AddComponent<BoxLayoutGroup>();
            layout.Direction = Direction;
            layout.Alignment = Alignment;
            layout.Spacing = Spacing;
            layout.Margin = Margin;
            layout.FlexSize = FlexSize;
            return Realize(go);
        }
    }

    public sealed class PLabel(string name) : PComponent(name ?? "Label")
    {
        public string Text { get; set; }
        public TextAnchor TextAlignment { get; set; } = TextAnchor.MiddleCenter;
        public TextStyleSetting TextStyle { get; set; }
        public Color BackColor { get; set; } = PUITuning.Colors.Transparent;

        public PLabel AddOnRealize(PUIDelegates.OnRealize callback)
        {
            AddRealize(callback);
            return this;
        }

        public PLabel SetKleiPinkColor()
        {
            BackColor = PUITuning.Colors.ButtonPinkStyle.inactiveColor;
            return this;
        }

        public override GameObject Build()
        {
            var go = new GameObject(Name);
            AddBackground(go, BackColor);
            if (!string.IsNullOrEmpty(Text))
                Place(AddText(go, "Text", TextStyle ?? PUITuning.Fonts.UILightStyle, Text), TextAlignment);
            RelativeLayoutGroup layout = go.AddComponent<RelativeLayoutGroup>();
            layout.Margin = Margin;
            layout.FlexSize = FlexSize;
            layout.Alignment = TextAlignment;
            return Realize(go);
        }
    }

    public sealed class PButton(string name) : PComponent(name ?? "Button")
    {
        internal static readonly RectOffset DefaultMargin = new(7, 7, 5, 5);
        public string Text { get; set; }
        public TextAnchor TextAlignment { get; set; } = TextAnchor.MiddleCenter;
        public TextStyleSetting TextStyle { get; set; }
        public ColorStyleSetting Color { get; set; }
        public Sprite Sprite { get; set; }
        public Vector2 SpriteSize { get; set; }
        public PUIDelegates.OnButtonPressed OnClick { get; set; }

        public PButton AddOnRealize(PUIDelegates.OnRealize callback)
        {
            AddRealize(callback);
            return this;
        }

        public PButton SetKleiPinkStyle()
        {
            TextStyle = PUITuning.Fonts.UILightStyle;
            Color = PUITuning.Colors.ButtonPinkStyle;
            return this;
        }

        public PButton SetKleiBlueStyle()
        {
            TextStyle = PUITuning.Fonts.UILightStyle;
            Color = PUITuning.Colors.ButtonBlueStyle;
            return this;
        }

        public static void SetButtonEnabled(GameObject button, bool enabled)
        {
            button.GetComponent<KButton>().isInteractable = enabled;
            KImage image = button.GetComponent<KImage>();
            image.Interactable = enabled;
            image.ApplyColorStyleSetting();
        }

        public override GameObject Build()
        {
            var go = new GameObject(Name);
            KImage background = go.AddComponent<KImage>();
            background.colorStyleSetting = Color ?? PUITuning.Colors.ButtonPinkStyle;
            background.ApplyColorStyleSetting();
            PUIDelegates.OnButtonPressed click = OnClick;
            KButton button = go.AddComponent<KButton>();
            button.bgImage = background;
            button.onClick = () => click?.Invoke(go);
            if (Sprite != null)
            {
                var icon = new GameObject("Image") { Parent = go };
                icon.AddComponent<Image>().sprite = Sprite;
                icon.transform.sizeDelta = SpriteSize;
            }
            if (!string.IsNullOrEmpty(Text))
                Place(AddText(go, "Text", TextStyle ?? PUITuning.Fonts.UILightStyle, Text), TextAlignment);
            RelativeLayoutGroup layout = go.AddComponent<RelativeLayoutGroup>();
            layout.Margin = Margin ?? DefaultMargin;
            layout.FlexSize = FlexSize;
            layout.Alignment = TextAlignment;
            return Realize(go);
        }
    }

    public sealed class PTextField(string name) : PComponent(name ?? "TextField")
    {
        public string Text { get; set; }
        public string PlaceholderText { get; set; }
        public int MinWidth { get; set; } = 32;
        public Color BackColor { get; set; } = PUITuning.Colors.BackgroundLight;
        public TextStyleSetting TextStyle { get; set; } = PUITuning.Fonts.TextDarkStyle;
        public TextStyleSetting PlaceholderStyle { get; set; } = PUITuning.Fonts.TextDarkStyle;
        public TextAnchor TextAlignment { get; set; } = TextAnchor.MiddleLeft;
        public int MaxLength { get; set; } = 256;
        public PUIDelegates.OnTextChanged OnTextChanged { get; set; }

        public PTextField AddOnRealize(PUIDelegates.OnRealize callback)
        {
            AddRealize(callback);
            return this;
        }

        public PTextField SetKleiBlueStyle()
        {
            TextStyle = PUITuning.Fonts.UILightStyle;
            BackColor = PUITuning.Colors.ButtonBlueStyle.inactiveColor;
            return this;
        }

        public static string GetText(GameObject field) => field.GetComponent<TMP_InputField>().text;

        // Same tree as PLib: a 1px border image around a "Text Area" holding the text and placeholder.
        public override GameObject Build()
        {
            TextStyleSetting style = TextStyle ?? PUITuning.Fonts.TextLightStyle;
            var go = new GameObject(Name);
            go.AddComponent<Image>().color = style.textColor;
            var area = new GameObject("Text Area") { Parent = go };
            area.AddComponent<Image>().color = BackColor;
            area.AddComponent<RectMask2D>();
            Stretch(area, 1);
            GameObject text = AddText(area, "Text", style, Text);
            Stretch(text, 0);
            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.textComponent = text.GetComponent<LocText>();
            input.textViewport = area.transform;
            input.text = Text ?? "";
            input.characterLimit = Math.Max(1, MaxLength);
            PUIDelegates.OnTextChanged changed = OnTextChanged;
            input.onEndEdit.AddListener(value => changed?.Invoke(go, value));
            if (PlaceholderText != null)
            {
                GameObject placeholder = AddText(area, "Placeholder Text", PlaceholderStyle ?? style, PlaceholderText);
                Stretch(placeholder, 0);
                input.placeholder = placeholder.GetComponent<LocText>();
            }
            LayoutElement size = go.AddComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = MinWidth + 2;
            size.minHeight = size.preferredHeight = style.fontSize * 1.25f + 2;
            size.flexibleWidth = FlexSize.x;
            size.flexibleHeight = FlexSize.y;
            size.layoutPriority = 2;
            return Realize(go);
        }
    }

    // Holds the combo box state; the pull-down list is not built because previews show it closed.
    public sealed class PComboBoxComponent : Behaviour
    {
        public TMP_Text SelectedLabel;
        public IListableOption Selected;
        public Action<GameObject, IListableOption> OnSelectionChanged;

        public void SetSelectedItem(IListableOption option, bool fireListener = false)
        {
            Selected = option;
            SelectedLabel.text = option?.GetProperName() ?? "";
            if (fireListener)
                OnSelectionChanged?.Invoke(gameObject, option);
        }
    }

    // Same tree as PLib: a button background, the selected item's label, then a down arrow.
    public sealed class PComboBox<T>(string name) : PComponent(name ?? "Dropdown") where T : class, IListableOption
    {
        internal static readonly Sprite Arrow = new() { name = "iconDown" };
        public IEnumerable<T> Content { get; set; }
        public T InitialItem { get; set; }
        public int MaxRowsShown { get; set; } = 6;
        public int MinWidth { get; set; }
        public Vector2 ArrowSize { get; set; } = new(8, 8);
        public TextStyleSetting TextStyle { get; set; }
        public ColorStyleSetting BackColor { get; set; }
        public PUIDelegates.OnDropdownChanged<T> OnOptionSelected { get; set; }

        public PComboBox<T> AddOnRealize(PUIDelegates.OnRealize callback)
        {
            AddRealize(callback);
            return this;
        }

        public PComboBox<T> SetKleiBlueStyle()
        {
            TextStyle = PUITuning.Fonts.UILightStyle;
            BackColor = PUITuning.Colors.ButtonBlueStyle;
            return this;
        }

        public static void SetSelectedItem(GameObject combo, IListableOption option, bool fireListener = false) =>
            combo.GetComponent<PComboBoxComponent>().SetSelectedItem(option, fireListener);

        public override GameObject Build()
        {
            TextStyleSetting style = TextStyle ?? PUITuning.Fonts.UILightStyle;
            var go = new GameObject(Name);
            KImage background = go.AddComponent<KImage>();
            background.colorStyleSetting = BackColor ?? PUITuning.Colors.ButtonBlueStyle;
            background.ApplyColorStyleSetting();
            // Unlike labels, the selected item stretches up to the arrow, keeping a 3px item margin.
            GameObject label = AddText(go, "SelectedItem", style, "");
            LocText labelText = label.GetComponent<LocText>();
            labelText.alignment = TextAlignmentOptions.MidlineLeft;
            labelText.margin = new Vector4(0, 0, 3, 0);
            if (MinWidth > 0)
            {
                LayoutElement size = label.AddComponent<LayoutElement>();
                size.minWidth = MinWidth;
            }
            var arrow = new GameObject("OpenImage") { Parent = go };
            Image image = arrow.AddComponent<Image>();
            image.sprite = Arrow;
            image.color = style.textColor;
            arrow.transform.sizeDelta = ArrowSize;
            PComboBoxComponent state = go.AddComponent<PComboBoxComponent>();
            state.SelectedLabel = label.GetComponent<LocText>();
            PUIDelegates.OnDropdownChanged<T> selected = OnOptionSelected;
            state.OnSelectionChanged = (source, option) => selected?.Invoke(source, option as T);
            state.SetSelectedItem(InitialItem);
            go.AddComponent<KButton>().bgImage = background;
            RelativeLayoutGroup layout = go.AddComponent<RelativeLayoutGroup>();
            layout.Margin = Margin ?? PButton.DefaultMargin;
            layout.FlexSize = FlexSize;
            layout.Alignment = TextAnchor.MiddleLeft;
            return Realize(go);
        }
    }

    public sealed class PScrollPane(string name) : PComponent(name ?? "Scroll")
    {
        public PComponent Child { get; set; }
        public bool ScrollVertical { get; set; }
        public int TrackSize { get; set; } = 16;

        public PScrollPane AddOnRealize(PUIDelegates.OnRealize callback)
        {
            AddRealize(callback);
            return this;
        }

        public override GameObject Build()
        {
            var go = new GameObject(Name);
            ScrollRect scroll = go.AddComponent<ScrollRect>();
            scroll.vertical = ScrollVertical;
            var viewport = new GameObject("Viewport") { Parent = go };
            viewport.transform.pivot = Vector2.up;
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = viewport.transform;
            GameObject content = Child.Build();
            content.Parent = viewport;
            scroll.content = content.transform;
            PScrollPaneLayout layout = go.AddComponent<PScrollPaneLayout>();
            layout.FlexSize = FlexSize;
            layout.TrackSize = TrackSize;
            return Realize(go);
        }
    }

    public sealed class PDialog(string name)
    {
        public static readonly RectOffset BUTTON_MARGIN = new(13, 13, 13, 13);
        private static readonly GameObject DialogParent = new("FrontEndManager");
        private readonly List<(string Key, string Text, string Tooltip, ColorStyleSetting Color)> buttons = new();
        private event PUIDelegates.OnRealize OnRealize;

        public string Name { get; } = name ?? "Dialog";
        public string Title { get; set; } = "Dialog";
        public GameObject Parent { get; set; } = DialogParent;
        public Vector2 Size { get; set; }
        public Vector2 MaxSize { get; set; }
        public bool Draggable { get; set; }
        public bool RoundToNearestEven { get; set; }
        public Color DialogBackColor { get; set; } = PUITuning.Colors.ButtonBlueStyle.inactiveColor;
        public PUIDelegates.OnDialogClosed DialogClosed { get; set; }
        public PPanel Body { get; } = new("Body")
        {
            Alignment = TextAnchor.UpperCenter,
            FlexSize = Vector2.one,
            Margin = new RectOffset(6, 6, 6, 6)
        };

        // Every dialog shown so far, newest last, so tests can inspect and close them.
        public static readonly List<GameObject> Shown = new();

        public static GameObject GetParentObject() => DialogParent;

        public PDialog AddButton(string key, string text, string tooltip = null,
            ColorStyleSetting backColor = null, TextStyleSetting foreColor = null)
        {
            buttons.Add((key, text, tooltip, backColor));
            return this;
        }

        public PDialog AddOnRealize(PUIDelegates.OnRealize callback)
        {
            OnRealize += callback;
            return this;
        }

        public GameObject Build()
        {
            var go = new GameObject(Name) { Parent = Parent };
            go.AddComponent<Image>().color = DialogBackColor;
            KScreen screen = go.AddComponent<KScreen>();
            screen.Closed = () => DialogClosed?.Invoke("close");
            GameObject title = new PLabel("Title")
            {
                Margin = new RectOffset(3, 4, 0, 0),
                Text = Title,
                TextStyle = new TextStyleSetting
                {
                    fontSize = ModTests.Ui.UiTypography.TitleSize,
                    textColor = PUITuning.Fonts.UILightStyle.textColor
                },
                FlexSize = Vector2.one
            }.SetKleiPinkColor().Build();
            title.Parent = go;
            GameObject close = new PButton("close")
            {
                Sprite = new Sprite { name = "cancel" },
                Margin = new RectOffset(4, 4, 4, 4),
                SpriteSize = new Vector2(16, 16),
                ToolTip = "Close"
            }.SetKleiBlueStyle().Build();
            close.Parent = go;
            GameObject body = Body.Build();
            body.Parent = go;
            var footer = new PPanel("Buttons")
            {
                Alignment = TextAnchor.LowerCenter,
                Spacing = 7,
                Direction = PanelDirection.Horizontal,
                Margin = new RectOffset(5, 5, 0, 10)
            };
            int count = 0;
            foreach (var spec in buttons)
            {
                var button = new PButton(spec.Key)
                {
                    Text = spec.Text,
                    ToolTip = spec.Tooltip,
                    Margin = BUTTON_MARGIN,
                    Color = spec.Color,
                    TextStyle = PUITuning.Fonts.UILightStyle,
                    OnClick = _ =>
                    {
                        screen.Closed = null;
                        go.SetActive(false);
                        DialogClosed?.Invoke(spec.Key);
                    }
                };
                if (spec.Color == null)
                {
                    if (++count >= buttons.Count)
                        button.SetKleiPinkStyle();
                    else
                        button.SetKleiBlueStyle();
                }
                footer.AddChild(button);
            }
            GameObject buttonRow = footer.Build();
            buttonRow.Parent = go;
            PGridLayoutGroup grid = go.AddComponent<PGridLayoutGroup>();
            grid.Title = title;
            grid.Close = close;
            grid.Body = body;
            grid.Buttons = buttonRow;
            grid.Size = Size;
            grid.MaxSize = MaxSize;
            OnRealize?.Invoke(go);
            return go;
        }

        public void Show()
        {
            Shown.Add(Build());
        }
    }
}
