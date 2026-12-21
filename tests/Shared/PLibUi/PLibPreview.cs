using System.Globalization;
using ModTests.Ui;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ModTests.Ui;

// Turns the stub GameObject tree that PLib builds into preview nodes, following PLib's layout rules.
// Mod tests call Dialog or Panel with what the mod built; nothing here is specific to one mod.
internal sealed class PLibPreview
{
    private const string ScrollbarTrack = "#2c303d";
    private const string ScrollbarThumb = "#8a93a8";

    private readonly Dictionary<string, float> scrollFractions;
    private readonly List<(UiNode Viewport, UiNode Content, UiNode Pane, int TrackSize, string Name)> panes = new();
    private readonly List<string> problems = new();

    private PLibPreview(Dictionary<string, float> scrollFractions)
    {
        this.scrollFractions = scrollFractions ?? new Dictionary<string, float>();
    }

    // Lays out a PDialog like PLib does: its preferred size, clamped between Size and MaxSize.
    public static (UiNode Root, UiReport Report) Dialog(GameObject dialog,
        Dictionary<string, float> scrollFractions = null)
    {
        var preview = new PLibPreview(scrollFractions);
        PGridLayoutGroup grid = dialog.GetComponent<PGridLayoutGroup>();
        UiNode root = preview.Convert(dialog);
        float width = grid.Size.x;
        UiPreview.Layout(root, width);
        float height = Math.Clamp(root.Box.Height, grid.Size.y, Math.Max(grid.Size.y, grid.MaxSize.y));
        UiPreview.Layout(root, width, height);
        preview.AddScrollbars();
        UiReport report = UiPreview.Layout(root, width, height);
        report.Problems.AddRange(preview.problems);
        return (root, report);
    }

    // Lays out any PLib panel at the given width, or its preferred width, and its preferred height.
    public static (UiNode Root, UiReport Report) Panel(GameObject panel, float width = -1,
        Dictionary<string, float> scrollFractions = null)
    {
        var preview = new PLibPreview(scrollFractions);
        UiNode root = preview.Convert(panel);
        UiPreview.Layout(root, width);
        preview.AddScrollbars();
        UiReport report = UiPreview.Layout(root, width);
        report.Problems.AddRange(preview.problems);
        return (root, report);
    }

    private UiNode Convert(GameObject go)
    {
        if (go.GetComponent<PGridLayoutGroup>() is { } grid)
            return ConvertDialog(go, grid);
        var node = new UiNode(go.name);
        Graphic fill = go.GetComponent<Graphic>();
        if (fill is not TMP_Text && !(go.GetComponent<Mask>() is { enabled: true, showMaskGraphic: false }))
            node.Fill = Hex(fill?.color);
        if (go.GetComponent<RectMask2D>() is { enabled: true } || go.GetComponent<Mask>() is { enabled: true })
            node.Clip = true;
        node.Tooltip = NullIfEmpty(go.GetComponent<ToolTip>()?.Text);

        if (go.GetComponent<CrewPortrait>() != null)
        {
            node.Fill = null;
            node.Icon = "portrait";
            if (ScrollsWithoutStencilMask(go))
                problems.Add(Path(go) + " is an animated portrait without a stencil Mask above it; " +
                    "the game draws it outside scroll areas.");
            return ApplyRect(go, node);
        }
        if (go.GetComponent<ScrollRect>() is { } scroll)
            return ConvertScroll(go, scroll, node);
        if (go.GetComponent<TMP_InputField>() is { } input)
            return ConvertInput(go, input, node);
        if (go.GetComponent<TMP_Text>() is { } text)
        {
            ApplyText(node, text);
            return ApplyRect(go, node);
        }
        if (go.GetComponent<Image>() is { sprite: { } sprite } image)
        {
            // Button icons: PLib sizes them from the sprite size.
            node.Fill = null;
            node.Icon = sprite.name;
            node.IconColor = Hex(image.color) ?? "#ffffff";
            return node.Size(go.transform.sizeDelta.x, go.transform.sizeDelta.y);
        }

        if (go.GetComponent<BoxLayoutGroup>() is { } box)
        {
            if (box.enabled)
            {
                node.Flow = box.Direction == PanelDirection.Horizontal ? UiFlow.Row : UiFlow.Column;
                node.Spacing = box.Spacing;
                Pad(node, box.Margin);
                Align(node, box.Alignment);
            }
            else
                node.Flow = UiFlow.Column;
            node.FlexibleWidth = box.FlexSize.x;
            node.FlexibleHeight = box.FlexSize.y;
        }
        else if (go.GetComponent<RelativeLayoutGroup>() is { } relative)
        {
            node.Flow = UiFlow.Row;
            Pad(node, relative.Margin);
            Align(node, relative.Alignment);
            node.FlexibleWidth = relative.FlexSize.x;
            node.FlexibleHeight = relative.FlexSize.y;
        }
        else
            node.Flow = UiFlow.Column;

        foreach (GameObject child in Children(go))
        {
            if (FoldBackground(node, child))
                continue;
            UiNode converted = Convert(child);
            if (go.GetComponent<RelativeLayoutGroup>() != null && converted.Text != null)
            {
                RectTransform rect = child.transform;
                if (rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one)
                {
                    // Text stretched over its label follows the label's width.
                    converted.MinWidth = 0;
                    converted.FlexibleWidth = 1;
                }
                else
                {
                    // PLib keeps label text at its preferred width, so long text overflows instead of shrinking.
                    converted.MinWidth = UiPreview.TextWidth(converted.Text, converted.FontSize);
                    converted.Ellipsis = false;
                }
            }
            node.Add(converted);
        }
        return ApplyLayoutElements(go, ApplyRect(go, node));
    }

    private UiNode ConvertDialog(GameObject go, PGridLayoutGroup grid)
    {
        var root = new UiNode(go.name)
        {
            Flow = UiFlow.Column,
            Fill = Hex(go.GetComponent<Image>()?.color)
        };
        UiNode title = Convert(grid.Title);
        title.FlexibleWidth = 1;
        var titleRow = new UiNode("TitleBar") { Flow = UiFlow.Row, FlexibleWidth = 1 }.Add(title, Convert(grid.Close));
        var body = new UiNode("BodyCell")
        {
            Flow = UiFlow.Column,
            PadLeft = 10,
            PadRight = 10,
            PadTop = 10,
            PadBottom = 10,
            FlexibleWidth = 1,
            FlexibleHeight = 1
        }.Add(Convert(grid.Body));
        return root.Add(titleRow, body, Convert(grid.Buttons));
    }

    // PLib scroll pane: a viewport that clips the content and a scrollbar that only shows on overflow.
    private UiNode ConvertScroll(GameObject go, ScrollRect scroll, UiNode node)
    {
        node.Fill = null;
        node.Flow = UiFlow.Row;
        node.MinWidth = 0;
        node.MinHeight = 0;
        PScrollPaneLayout layout = go.GetComponent<PScrollPaneLayout>();
        node.FlexibleWidth = layout?.FlexSize.x ?? 0;
        node.FlexibleHeight = layout?.FlexSize.y ?? 0;
        GameObject viewportObject = scroll.viewport.gameObject;
        var viewport = new UiNode(viewportObject.name)
        {
            Flow = UiFlow.Column,
            Scrolls = true,
            Clip = true,
            FlexibleWidth = 1,
            FlexibleHeight = 1,
            MinWidth = 0,
            MinHeight = 0
        };
        if (!(viewportObject.GetComponent<Mask>() is { enabled: true, showMaskGraphic: false }))
            viewport.Fill = Hex(viewportObject.GetComponent<Image>()?.color);
        UiNode content = Convert(scroll.content.gameObject);
        content.FlexibleWidth = 1;
        viewport.Add(content);
        node.Add(viewport);
        panes.Add((viewport, content, node, layout?.TrackSize ?? 16, go.name));
        return ApplyLayoutElements(go, node);
    }

    private void AddScrollbars()
    {
        foreach (var pane in panes)
        {
            float overflow = pane.Content.Box.Height - pane.Viewport.Box.Height;
            if (overflow <= UiBox.Tolerance || pane.Viewport.Box.Height <= 0)
                continue;
            float fraction = Math.Clamp(scrollFractions.GetValueOrDefault(pane.Name), 0, 1);
            pane.Viewport.ScrollOffset = overflow * fraction;
            float track = pane.Viewport.Box.Height;
            var thumb = new UiNode("Handle")
            {
                Fill = ScrollbarThumb,
                AnchorY = fraction
            }.Size(pane.TrackSize - 4, Math.Max(16, track * track / pane.Content.Box.Height));
            pane.Pane.Add(new UiNode("Scrollbar")
            {
                Fill = ScrollbarTrack,
                MinWidth = pane.TrackSize,
                PreferredWidth = pane.TrackSize,
                FlexibleHeight = 1
            }.Add(thumb));
        }
    }

    // PTextField: a border image around a "Text Area" that shows the text or the placeholder.
    private UiNode ConvertInput(GameObject go, TMP_InputField input, UiNode node)
    {
        node.Flow = UiFlow.Column;
        GameObject areaObject = input.textViewport.gameObject;
        RectTransform areaRect = areaObject.transform;
        node.PadLeft = areaRect.offsetMin.x;
        node.PadBottom = areaRect.offsetMin.y;
        node.PadRight = -areaRect.offsetMax.x;
        node.PadTop = -areaRect.offsetMax.y;
        var area = new UiNode(areaObject.name)
        {
            Flow = UiFlow.Column,
            Fill = Hex(areaObject.GetComponent<Image>()?.color),
            Clip = areaObject.GetComponent<RectMask2D>() != null,
            FlexibleWidth = 1,
            FlexibleHeight = 1
        };
        TMP_Text shown = string.IsNullOrEmpty(input.text) && input.placeholder is TMP_Text placeholder
            ? placeholder
            : input.textComponent;
        var text = new UiNode(shown.gameObject.name) { FlexibleWidth = 1, FlexibleHeight = 1 };
        ApplyText(text, shown);
        text.Text = shown == input.textComponent ? input.text : shown.text;
        // Typed text scrolls sideways inside the field instead of growing it.
        text.Ellipsis = true;
        area.Add(text);
        node.Add(area);
        return ApplyLayoutElements(go, node);
    }

    private static void ApplyText(UiNode node, TMP_Text text)
    {
        node.Text = text.text ?? "";
        node.TextColor = Hex(text.color) ?? "#000000";
        node.FontSize = text.fontSize;
        node.Bold = (text.fontStyle & FontStyles.Bold) != 0;
        node.Ellipsis = text.overflowMode == TextOverflowModes.Ellipsis;
        node.CenterText = text.alignment is TextAlignmentOptions.Center or TextAlignmentOptions.Midline;
        node.PadLeft = text.margin.x;
        node.PadTop = text.margin.y;
        node.PadRight = text.margin.z;
        node.PadBottom = text.margin.w;
    }

    // Stretched ignore-layout children with an image are backgrounds; draw them on the parent instead.
    private static bool FoldBackground(UiNode parent, GameObject child)
    {
        RectTransform rect = child.transform;
        Image image = child.GetComponent<Image>();
        if (image == null || child.GetComponent<LayoutElement>() is not { ignoreLayout: true } ||
            rect.anchorMin != Vector2.zero || rect.anchorMax != Vector2.one)
            return false;
        if (image.color.a > 0)
            parent.Fill = Hex(image.color);
        if (child.GetComponent<Outline>() is { } outline)
            parent.Border = Hex(outline.effectColor);
        return true;
    }

    private static UiNode ApplyRect(GameObject go, UiNode node)
    {
        if (go.GetComponent<LayoutElement>() is not { ignoreLayout: true })
            return node;
        RectTransform rect = go.transform;
        node.IgnoreLayout = true;
        node.AnchorX = rect.anchorMin.x;
        node.AnchorY = 1 - rect.anchorMin.y;
        node.OffsetX = rect.anchoredPosition.x;
        node.OffsetY = -rect.anchoredPosition.y;
        node.Size(rect.sizeDelta.x, rect.sizeDelta.y);
        return node;
    }

    // Unity uses the highest-priority layout element; within one priority the largest value wins.
    private static UiNode ApplyLayoutElements(GameObject go, UiNode node)
    {
        foreach (LayoutElement element in go.GetComponents<LayoutElement>()
            .Where(element => element.enabled && !element.ignoreLayout).OrderBy(element => element.layoutPriority))
        {
            bool overrides = element.layoutPriority > 1;
            node.MinWidth = Pick(node.MinWidth, element.minWidth, overrides);
            node.PreferredWidth = Pick(node.PreferredWidth, element.preferredWidth, overrides);
            node.MinHeight = Pick(node.MinHeight, element.minHeight, overrides);
            node.PreferredHeight = Pick(node.PreferredHeight, element.preferredHeight, overrides);
            if (element.flexibleWidth >= 0)
                node.FlexibleWidth = overrides ? element.flexibleWidth : Math.Max(node.FlexibleWidth, element.flexibleWidth);
            if (element.flexibleHeight >= 0)
                node.FlexibleHeight = overrides ? element.flexibleHeight : Math.Max(node.FlexibleHeight, element.flexibleHeight);
        }
        if (node.PreferredWidth >= 0 && node.MinWidth < 0)
            node.MinWidth = node.PreferredWidth;
        if (node.PreferredHeight >= 0 && node.MinHeight < 0)
            node.MinHeight = node.PreferredHeight;
        return node;
    }

    private static float Pick(float current, float value, bool overrides) =>
        value < 0 ? current : overrides || current < 0 ? value : Math.Max(current, value);

    private static void Pad(UiNode node, RectOffset margin)
    {
        if (margin == null)
            return;
        node.PadLeft = margin.left;
        node.PadRight = margin.right;
        node.PadTop = margin.top;
        node.PadBottom = margin.bottom;
    }

    private static void Align(UiNode node, TextAnchor anchor)
    {
        int index = node.Flow == UiFlow.Row ? (int)anchor % 3 : (int)anchor / 3;
        node.CenterContent = index == 1;
        node.EndContent = index == 2;
    }

    // RectMask2D does not clip animated portraits, so a scroll pane needs a stencil Mask between them.
    private static bool ScrollsWithoutStencilMask(GameObject go)
    {
        for (GameObject parent = go.Parent; parent != null; parent = parent.Parent)
        {
            if (parent.GetComponent<Mask>() is { enabled: true })
                return false;
            if (parent.GetComponent<ScrollRect>() != null)
                return true;
        }
        return false;
    }

    private static IEnumerable<GameObject> Children(GameObject go) =>
        go.transform.Children.Select(child => child.gameObject).Where(child => child.activeSelf);

    private static string Path(GameObject go) =>
        go.Parent == null ? go.name : Path(go.Parent) + "/" + go.name;

    private static string NullIfEmpty(string text) => string.IsNullOrEmpty(text) ? null : text;

    private static string Hex(Color? color)
    {
        if (color is not { } value || value.a <= 0)
            return null;
        return "#" + Channel(value.r) + Channel(value.g) + Channel(value.b);
    }

    private static string Channel(float value) =>
        ((int)Math.Round(Math.Clamp(value, 0, 1) * 255)).ToString("x2", CultureInfo.InvariantCulture);
}
