using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;

namespace ModTests.Ui
{
    // Stub-independent UI tree. Each test project converts the objects its mod builds into this.
    public enum UiFlow { Free, Row, Column }

    public readonly struct UiBox(float x, float y, float width, float height)
    {
        internal const float Tolerance = 0.5f;
        public readonly float X = x, Y = y, Width = width, Height = height;
        public float Right => X + Width;
        public float Bottom => Y + Height;

        public bool Contains(UiBox other) => other.X >= X - Tolerance && other.Y >= Y - Tolerance &&
            other.Right <= Right + Tolerance && other.Bottom <= Bottom + Tolerance;

        public bool Overlaps(UiBox other) => Math.Min(Right, other.Right) - Math.Max(X, other.X) > Tolerance &&
            Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y) > Tolerance;
    }

    public sealed class UiNode(string name)
    {
        public string Name = name;
        public UiFlow Flow;
        public float Spacing;
        public float PadLeft, PadRight, PadTop, PadBottom;
        // -1 means "not set", like Unity's LayoutElement.
        public float MinWidth = -1, PreferredWidth = -1, FlexibleWidth;
        public float MinHeight = -1, PreferredHeight = -1, FlexibleHeight;
        // Places this node at a fixed size and anchor instead of in the parent's row or column.
        public bool IgnoreLayout;
        // Where a free node is pinned in its parent; 0,0 is the top left.
        public float AnchorX = 0.5f, AnchorY = 0.5f;
        // Moves a pinned node away from its anchor, like RectTransform.anchoredPosition with y pointing down.
        public float OffsetX, OffsetY;
        public bool CenterContent;
        // Packs a row or column at its end, like a right-aligned layout group.
        public bool EndContent;
        public bool Clip;
        public bool Scrolls;
        // How far a scrolling node's content has moved up or left, in pixels.
        public float ScrollOffset;
        public string Fill;
        // Outline drawn around the fill, like the game's bordered button sprite.
        public string Border;
        public string Text;
        public string TextColor = "#1e1e1e";
        public float FontSize = 14;
        public bool Ellipsis;
        public bool CenterText;
        // The game's sprite name. UI_PREVIEW_SPRITES/<name>.png is drawn when present; otherwise a
        // stand-in is drawn for the known names below, or a plain square.
        public string Icon;
        public string IconColor = "#2a2d3a";
        public float Rotation;
        public string Tooltip;
        public readonly List<UiNode> Children = new();
        public UiBox Box { get; internal set; }

        public UiNode Add(params UiNode[] nodes)
        {
            Children.AddRange(nodes);
            return this;
        }

        public UiNode Size(float width, float height)
        {
            MinWidth = PreferredWidth = width;
            MinHeight = PreferredHeight = height;
            return this;
        }

        public IEnumerable<UiNode> Descendants()
        {
            yield return this;
            foreach (UiNode child in Children)
                foreach (UiNode node in child.Descendants())
                    yield return node;
        }

        public UiNode Find(string name) => Descendants().First(node => node.Name == name);
    }

    public sealed class UiReport
    {
        // Content that sticks out, gets cut off, overlaps, or does not fit.
        public readonly List<string> Problems = new();
        // Expected trade-offs, such as long names shortened with an ellipsis.
        public readonly List<string> Notes = new();
        // Fewer objects and masks mean less work for Unity's layout and rendering.
        public int Nodes, Texts, Clips;
    }

    public static class UiPreview
    {
        // Approximates the game font; real text may be a few pixels wider or narrower.
        private const float CharWidth = 0.6f;
        private const float LineHeight = 1.25f;

        // Lays out the tree at its preferred size, or at the given size, and checks it.
        public static UiReport Layout(UiNode root, float width = -1, float height = -1)
        {
            if (width < 0)
                width = Measure(root, true).Preferred;
            if (height < 0)
                height = Measure(root, false).Preferred;
            Arrange(root, 0, 0, width, height);
            return Check(root);
        }

        public static float TextWidth(string text, float fontSize) =>
            text.Split('\n').Max(line => line.Length) * fontSize * CharWidth;

        public static float TextHeight(string text, float fontSize) =>
            text.Split('\n').Length * fontSize * LineHeight;

        private readonly record struct Size(float Min, float Preferred, float Flexible);

        private static Size Measure(UiNode node, bool horizontal)
        {
            float min = 0, preferred = 0;
            if (node.Text != null)
            {
                preferred = horizontal ? TextWidth(node.Text, node.FontSize) : TextHeight(node.Text, node.FontSize);
                min = horizontal && node.Ellipsis ? 0 : preferred;
            }
            bool along = horizontal ? node.Flow == UiFlow.Row : node.Flow == UiFlow.Column;
            float contentMin = 0, contentPreferred = 0;
            int count = 0;
            if (node.Flow != UiFlow.Free)
                foreach (UiNode child in node.Children)
                {
                    if (child.IgnoreLayout)
                        continue;
                    Size size = Measure(child, horizontal);
                    contentMin = along ? contentMin + size.Min : Math.Max(contentMin, size.Min);
                    contentPreferred = along ? contentPreferred + size.Preferred : Math.Max(contentPreferred, size.Preferred);
                    count++;
                }
            if (along && count > 1)
            {
                contentMin += node.Spacing * (count - 1);
                contentPreferred += node.Spacing * (count - 1);
            }
            float padding = horizontal ? node.PadLeft + node.PadRight : node.PadTop + node.PadBottom;
            min = Math.Max(min, contentMin) + padding;
            preferred = Math.Max(preferred, contentPreferred) + padding;
            float setMin = horizontal ? node.MinWidth : node.MinHeight;
            float setPreferred = horizontal ? node.PreferredWidth : node.PreferredHeight;
            if (setMin >= 0)
                min = setMin;
            if (setPreferred >= 0)
                preferred = setPreferred;
            return new Size(min, Math.Max(min, preferred), horizontal ? node.FlexibleWidth : node.FlexibleHeight);
        }

        private static void Arrange(UiNode node, float x, float y, float width, float height)
        {
            node.Box = new UiBox(x, y, width, height);
            float innerX = x + node.PadLeft, innerY = y + node.PadTop;
            float innerWidth = width - node.PadLeft - node.PadRight;
            float innerHeight = height - node.PadTop - node.PadBottom;
            var flowing = new List<UiNode>();
            foreach (UiNode child in node.Children)
            {
                if (node.Flow != UiFlow.Free && !child.IgnoreLayout)
                {
                    flowing.Add(child);
                    continue;
                }
                float w = Measure(child, true).Preferred, h = Measure(child, false).Preferred;
                Arrange(child, innerX + (innerWidth - w) * child.AnchorX + child.OffsetX,
                    innerY + (innerHeight - h) * child.AnchorY + child.OffsetY, w, h);
            }
            if (flowing.Count == 0)
                return;
            bool horizontal = node.Flow == UiFlow.Row;
            float main = horizontal ? innerWidth : innerHeight;
            float cross = horizontal ? innerHeight : innerWidth;
            Size[] sizes = flowing.Select(child => Measure(child, horizontal)).ToArray();
            float spacing = node.Spacing * (flowing.Count - 1);
            float totalMin = sizes.Sum(size => size.Min) + spacing;
            float totalPreferred = sizes.Sum(size => size.Preferred) + spacing;
            float totalFlexible = sizes.Sum(size => size.Flexible);
            if (node.Scrolls)
                main = Math.Max(main, totalPreferred);
            // Same shrink and grow rules as Unity's horizontal and vertical layout groups.
            float shrink = totalPreferred > totalMin ? Math.Clamp((main - totalMin) / (totalPreferred - totalMin), 0, 1) : 1;
            float extra = Math.Max(0, main - totalPreferred);
            float[] lengths = sizes.Select(size => size.Min + (size.Preferred - size.Min) * shrink +
                (totalFlexible > 0 ? extra * size.Flexible / totalFlexible : 0)).ToArray();
            float used = lengths.Sum() + spacing;
            float position = node.EndContent ? Math.Max(0, main - used)
                : node.CenterContent ? Math.Max(0, (main - used) / 2) : 0;
            if (node.Scrolls)
                position -= node.ScrollOffset;
            for (int i = 0; i < flowing.Count; i++)
            {
                Size crossSize = Measure(flowing[i], !horizontal);
                float length = Math.Max(crossSize.Min, Math.Min(cross, crossSize.Flexible > 0 ? cross : crossSize.Preferred));
                float offset = (cross - length) / 2;
                if (horizontal)
                    Arrange(flowing[i], innerX + position, innerY + offset, lengths[i], length);
                else
                    Arrange(flowing[i], innerX + offset, innerY + position, length, lengths[i]);
                position += lengths[i] + node.Spacing;
            }
        }

        public static UiReport Check(UiNode root)
        {
            var report = new UiReport();
            Check(root, null, root.Name, report);
            return report;
        }

        private static void Check(UiNode node, UiNode parent, string path, UiReport report)
        {
            report.Nodes++;
            if (node.Clip)
                report.Clips++;
            if (OutsideParent(node, parent))
                report.Problems.Add(path + (parent.Clip ? " is cut off by " : " sticks out of ") + parent.Name + ".");
            if (node.Text != null)
            {
                report.Texts++;
                if (TextTooWide(node))
                {
                    if (node.Ellipsis)
                        report.Notes.Add(path + " is shortened: \"" + node.Text.Replace('\n', ' ') + "\".");
                    else
                        report.Problems.Add(path + " text is wider than its box.");
                }
                if (TextHeight(node.Text, node.FontSize) > node.Box.Height - node.PadTop - node.PadBottom + UiBox.Tolerance)
                    report.Problems.Add(path + " text is taller than its box.");
            }
            for (int i = 0; i < node.Children.Count; i++)
                for (int j = i + 1; j < node.Children.Count; j++)
                    // A pinned overlay over a laid-out sibling is on purpose, such as a portrait in a row's padding.
                    if (node.Children[i].IgnoreLayout == node.Children[j].IgnoreLayout &&
                        node.Children[i].Box.Overlaps(node.Children[j].Box))
                        report.Problems.Add(path + "/" + node.Children[i].Name + " overlaps " + node.Children[j].Name + ".");
            foreach (UiNode child in node.Children)
                Check(child, node, path + "/" + child.Name, report);
        }

        private static bool OutsideParent(UiNode node, UiNode parent) =>
            parent != null && !parent.Scrolls && !parent.Box.Contains(node.Box);

        private static bool TextTooWide(UiNode node) => node.Text != null &&
            TextWidth(node.Text, node.FontSize) > node.Box.Width - node.PadLeft - node.PadRight + UiBox.Tolerance;

        // Writes SVG, plus PNG when rsvg-convert is installed, only when UI_PREVIEW_DIR is set.
        public static string Save(string mod, string scenario, UiNode root, UiReport report)
        {
            string directory = Environment.GetEnvironmentVariable("UI_PREVIEW_DIR");
            if (string.IsNullOrEmpty(directory))
                return null;
            directory = Path.Combine(directory, mod);
            Directory.CreateDirectory(directory);
            string svg = Path.Combine(directory, scenario + ".svg");
            File.WriteAllText(svg, Svg(root, report));
            try
            {
                using Process process = Process.Start(new ProcessStartInfo("rsvg-convert",
                    new[] { svg, "-o", Path.ChangeExtension(svg, ".png") })
                { UseShellExecute = false });
                process.WaitForExit();
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // PNG output is optional.
            }
            return svg;
        }

        public static string Svg(UiNode root, UiReport report)
        {
            var body = new StringBuilder();
            int clipId = 0;
            Draw(root, null, body, ref clipId);
            var footer = new List<string>
            {
                $"{report.Nodes} UI objects, {report.Texts} texts, {report.Clips} masks. " +
                    "Approximate preview from test stubs; check final visuals in game."
            };
            footer.AddRange(report.Problems.Select(problem => "Problem: " + problem));
            footer.AddRange(report.Notes.Select(note => "Note: " + note));
            const float FooterLine = 16;
            float width = Math.Max(Math.Max(root.Box.Right, 640), footer.Max(line => line.Length) * 6.5f) + 16;
            float height = root.Box.Bottom + 28 + footer.Count * FooterLine;
            var svg = new StringBuilder()
                .Append(Invariant($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" "))
                .Append(Invariant($"viewBox=\"-8 -8 {width} {height}\" font-family=\"DejaVu Sans, Arial, sans-serif\">"))
                .Append(Invariant($"<rect x=\"-8\" y=\"-8\" width=\"{width}\" height=\"{height}\" fill=\"#292930\"/>"))
                .Append(TintFilters(root))
                .Append(body);
            float y = root.Box.Bottom + 20;
            foreach (string line in footer)
            {
                string color = line.StartsWith("Problem", StringComparison.Ordinal) ? "#ff8080" : "#c8c8cf";
                svg.Append(Invariant($"<text x=\"0\" y=\"{y}\" font-size=\"11\" fill=\"{color}\">{Escape(line)}</text>"));
                y += FooterLine;
            }
            return svg.Append("</svg>\n").ToString();
        }

        private static void Draw(UiNode node, UiNode parent, StringBuilder svg, ref int clipId)
        {
            UiBox box = node.Box;
            svg.Append("<g>");
            if (node.Tooltip != null)
                svg.Append("<title>").Append(Escape(node.Tooltip)).Append("</title>");
            if (node.Fill != null)
            {
                string border = node.Border == null ? "" : Invariant($" rx=\"2\" stroke=\"{node.Border}\"");
                svg.Append(Invariant($"<rect x=\"{box.X}\" y=\"{box.Y}\" width=\"{box.Width}\" height=\"{box.Height}\" fill=\"{node.Fill}\"{border}/>"));
            }
            if (node.Icon != null)
                DrawIcon(node, svg);
            if (node.Text != null)
                DrawText(node, svg);
            bool clip = node.Clip || node.Scrolls;
            if (clip)
            {
                clipId++;
                svg.Append(Invariant($"<clipPath id=\"clip{clipId}\"><rect x=\"{box.X}\" y=\"{box.Y}\" width=\"{box.Width}\" height=\"{box.Height}\"/></clipPath>"))
                    .Append(Invariant($"<g clip-path=\"url(#clip{clipId})\">"));
            }
            foreach (UiNode child in node.Children)
                Draw(child, node, svg, ref clipId);
            if (clip)
                svg.Append("</g>");
            if (OutsideParent(node, parent) || (TextTooWide(node) && !node.Ellipsis))
                svg.Append(Invariant($"<rect x=\"{box.X}\" y=\"{box.Y}\" width=\"{box.Width}\" height=\"{box.Height}\" fill=\"none\" stroke=\"#ff3030\" stroke-width=\"2\" stroke-dasharray=\"4 2\"/>"));
            svg.Append("</g>");
        }

        private static void DrawText(UiNode node, StringBuilder svg)
        {
            UiBox box = node.Box;
            float room = box.Width - node.PadLeft - node.PadRight;
            string[] lines = node.Text.Split('\n');
            float lineHeight = node.FontSize * LineHeight;
            float top = box.Y + node.PadTop + (box.Height - node.PadTop - node.PadBottom - lines.Length * lineHeight) / 2;
            float x = node.CenterText ? box.X + node.PadLeft + room / 2 : box.X + node.PadLeft;
            string anchor = node.CenterText ? "middle" : "start";
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (node.Ellipsis && line.Length * node.FontSize * CharWidth > room)
                {
                    int keep = Math.Max(0, (int)(room / (node.FontSize * CharWidth)) - 1);
                    line = line.Substring(0, Math.Min(keep, line.Length)) + "…";
                }
                float y = top + i * lineHeight + node.FontSize;
                svg.Append(Invariant($"<text x=\"{x}\" y=\"{y}\" font-size=\"{node.FontSize}\" fill=\"{node.TextColor}\" text-anchor=\"{anchor}\">"))
                    .Append(Escape(line)).Append("</text>");
            }
        }

        private static readonly string[] PrioritySprites =
        {
            "icon_priority_disabled", "icon_priority_down_2", "icon_priority_down",
            "icon_priority_flat", "icon_priority_up", "icon_priority_up_2"
        };
        private static readonly ConcurrentDictionary<string, string> SpriteCache = new();

        // Reads UI_PREVIEW_SPRITES/<name>.png once per run; null when the folder or file is missing.
        private static string SpriteData(string name)
        {
            string directory = Environment.GetEnvironmentVariable("UI_PREVIEW_SPRITES");
            if (string.IsNullOrEmpty(directory))
                return null;
            return SpriteCache.GetOrAdd(Path.Combine(directory, name + ".png"), path => File.Exists(path)
                ? "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(path))
                : null);
        }

        private static void DrawIcon(UiNode node, StringBuilder svg)
        {
            UiBox box = node.Box;
            float cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2;
            float r = Math.Min(box.Width, box.Height) / 2;
            string color = node.IconColor;
            svg.Append(Invariant($"<g transform=\"rotate({node.Rotation} {cx} {cy})\">"));
            string sprite = SpriteData(node.Icon);
            if (sprite != null)
            {
                // Unity multiplies the sprite by the image colour; game icons are mostly white.
                svg.Append(Invariant($"<image x=\"{box.X}\" y=\"{box.Y}\" width=\"{box.Width}\" height=\"{box.Height}\" href=\"{sprite}\""));
                if (!string.Equals(color, "#ffffff", StringComparison.OrdinalIgnoreCase))
                    svg.Append(Invariant($" filter=\"url(#tint{color.Substring(1).ToLowerInvariant()})\""));
                svg.Append("/></g>");
                return;
            }
            int priority = Array.IndexOf(PrioritySprites, node.Icon);
            switch (node.Icon)
            {
                case "game_speed_play":
                    svg.Append(Invariant($"<path d=\"M{cx - r * 0.5f} {cy - r * 0.7f}L{cx + r * 0.6f} {cy}L{cx - r * 0.5f} {cy + r * 0.7f}Z\" fill=\"{color}\"/>"));
                    break;
                case "cancel":
                    svg.Append(Invariant($"<path d=\"M{cx - r * 0.6f} {cy - r * 0.6f}L{cx + r * 0.6f} {cy + r * 0.6f}M{cx + r * 0.6f} {cy - r * 0.6f}L{cx - r * 0.6f} {cy + r * 0.6f}\" stroke=\"{color}\" stroke-width=\"2.5\"/>"));
                    break;
                case "options":
                    for (int i = -1; i <= 1; i++)
                        svg.Append(Invariant($"<circle cx=\"{cx + i * r * 0.5f}\" cy=\"{cy}\" r=\"{Math.Max(1.2f, r * 0.12f)}\" fill=\"{color}\"/>"));
                    break;
                case "cog":
                    svg.Append(Invariant($"<circle cx=\"{cx}\" cy=\"{cy}\" r=\"{r * 0.45f}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"{r * 0.3f}\" stroke-dasharray=\"{r * 0.25f} {r * 0.2f}\"/>"))
                        .Append(Invariant($"<circle cx=\"{cx}\" cy=\"{cy}\" r=\"{r * 0.3f}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"{r * 0.15f}\"/>"));
                    break;
                case "up":
                case "down":
                    float d = node.Icon == "up" ? -1 : 1;
                    float rx = box.Width * 0.4f, ry = box.Height * 0.4f;
                    svg.Append(Invariant($"<path d=\"M{cx - rx} {cy - d * ry}L{cx} {cy + d * ry}L{cx + rx} {cy - d * ry}Z\" fill=\"{color}\"/>"));
                    break;
                case "planet":
                    svg.Append(Invariant($"<circle cx=\"{cx}\" cy=\"{cy}\" r=\"{r * 0.9f}\" fill=\"#b98a4a\" stroke=\"#70542d\"/>"))
                        .Append(Invariant($"<path d=\"M{cx - r * 0.8f} {cy}h{r * 1.6f}\" stroke=\"#6fc3c9\" stroke-width=\"2\"/>"));
                    break;
                case "portrait":
                    svg.Append(Invariant($"<circle cx=\"{cx}\" cy=\"{cy - r * 0.25f}\" r=\"{r * 0.45f}\" fill=\"#f2c9a0\" stroke=\"#5d6270\"/>"))
                        .Append(Invariant($"<path d=\"M{cx - r * 0.8f} {cy + r}Q{cx} {cy + r * 0.1f} {cx + r * 0.8f} {cy + r}Z\" fill=\"#4f7fb8\"/>"));
                    break;
                case "rocket":
                    svg.Append(Invariant($"<path d=\"M{cx} {cy - r}L{cx + r * 0.5f} {cy + r * 0.6f}H{cx - r * 0.5f}Z\" fill=\"#c9ced7\" stroke=\"#5d6270\"/>"));
                    break;
                default:
                    if (priority >= 0)
                        DrawPriority(priority, cx, cy, r, color, svg);
                    else
                        svg.Append(Invariant($"<rect x=\"{cx - r * 0.7f}\" y=\"{cy - r * 0.7f}\" width=\"{r * 1.4f}\" height=\"{r * 1.4f}\" fill=\"none\" stroke=\"{color}\"/>"));
                    break;
            }
            svg.Append("</g>");
        }

        // Stand-ins for the game's priority sprites: 0 is disabled, 3 is neutral, and higher values point up.
        private static void DrawPriority(int value, float cx, float cy, float r, string color, StringBuilder svg)
        {
            float s = r * 0.5f;
            if (value == 3)
            {
                svg.Append(Invariant($"<rect x=\"{cx - s}\" y=\"{cy - 2}\" width=\"{s * 2}\" height=\"4\" fill=\"{color}\"/>"));
                return;
            }
            if (value == 0)
            {
                svg.Append(Invariant($"<path d=\"M{cx - s} {cy - s}L{cx + s} {cy + s}M{cx + s} {cy - s}L{cx - s} {cy + s}\" stroke=\"{color}\" stroke-width=\"1.5\"/>"));
                return;
            }
            float direction = value > 3 ? -1 : 1;
            int count = value == 1 || value == 5 ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                float y = cy + (i * 7 - (count - 1) * 3.5f);
                svg.Append(Invariant($"<path d=\"M{cx - s} {y - direction * 4}L{cx} {y + direction * 5}L{cx + s} {y - direction * 4}Z\" fill=\"{color}\"/>"));
            }
        }

        // One multiply filter per icon colour, so tinted sprites look like Unity's Image.color.
        private static string TintFilters(UiNode root)
        {
            var svg = new StringBuilder("<defs>");
            foreach (string color in root.Descendants()
                .Where(node => node.Icon != null && SpriteData(node.Icon) != null)
                .Select(node => node.IconColor.ToLowerInvariant()).Distinct())
            {
                int value = int.Parse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                float red = (value >> 16) / 255f, green = ((value >> 8) & 0xff) / 255f, blue = (value & 0xff) / 255f;
                svg.Append(Invariant($"<filter id=\"tint{color.Substring(1)}\"><feColorMatrix type=\"matrix\" "))
                    .Append(Invariant($"values=\"{red} 0 0 0 0 0 {green} 0 0 0 0 0 {blue} 0 0 0 0 0 1 0\"/></filter>"));
            }
            return svg.Append("</defs>").ToString();
        }

        private static string Escape(string text) => WebUtility.HtmlEncode(text);

        private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
    }
}
