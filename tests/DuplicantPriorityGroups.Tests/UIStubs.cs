using UnityEngine;
using UnityEngine.UI;

namespace TMPro
{
    public sealed class TMP_Text : Component
    {
        public string text;
    }
    public sealed class TMP_InputField : Component
    {
        public string text;
        public System.Action<string> Changed;
        public void SetText(string value)
        {
            text = value;
            Changed?.Invoke(value);
        }
    }
}

namespace PeterHan.PLib.UI
{
    public enum PanelDirection { Horizontal, Vertical }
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
        public PButton SetKleiBlueStyle() => this;
        public PButton AddOnRealize(System.Action<GameObject> callback)
        {
            Realized += callback;
            return this;
        }
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            KButton button = go.AddComponent<KButton>();
            button.onClick = () => OnClick?.Invoke(go);
            var label = new GameObject("Text");
            label.transform.SetParent(go.transform, false);
            label.AddComponent<TMPro.TMP_Text>().text = Text;
            var icon = new GameObject("Icon");
            icon.transform.SetParent(go.transform, false);
            button.fgImage = icon.AddComponent<Image>();
            go.AddComponent<ToolTip>().Text = ToolTip;
            return Realize(go);
        }
    }
    public sealed class PLabel(string name) : PComponent(name)
    {
        public string Text { get; set; }
        public object TextStyle { get; set; }
        public PLabel AddOnRealize(System.Action<GameObject> callback)
        {
            Realized += callback;
            return this;
        }
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            go.AddComponent<TMPro.TMP_Text>().text = Text;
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
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            TMPro.TMP_InputField input = go.AddComponent<TMPro.TMP_InputField>();
            input.text = Text;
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
        public void AddButton(string key, string text, object tooltip, object color, object textStyle) { }
        public void AddOnRealize(System.Action<GameObject> callback) => Realized += callback;
        public void Show() => Active = Build();
        public override GameObject Build()
        {
            var go = new GameObject(Name);
            go.transform.SetParent(Parent.transform, false);
            Body.Build().transform.SetParent(go.transform, false);
            go.AddComponent<KScreen>().Closed = () => DialogClosed?.Invoke("close");
            return Realize(go);
        }
    }
    public static class PUITuning
    {
        public static class Fonts { public static object TextDarkStyle = new(); }
        public static class Images { public static Sprite Arrow = new(); }
        public static class Colors { public static Color SelectionBackground = Color.clear; }
    }
}
