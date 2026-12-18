using System.Collections.Concurrent;
using System.Globalization;

namespace ModTests.Ui
{
    // Where to draw one icon: the centre, the half size, and the colour from UiNode.IconColor.
    public readonly record struct UiIcon(UiBox Box, string Color)
    {
        public float Cx => Box.X + Box.Width / 2;
        public float Cy => Box.Y + Box.Height / 2;
        public float R => Math.Min(Box.Width, Box.Height) / 2;

        // Formats SVG numbers with a dot whatever the machine's culture is.
        public static string Svg(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
    }

    // Hand-drawn stand-ins for game sprites, by sprite name. Shared code only knows icons that
    // several mods use; a mod registers its own from its preview adapter, so this file stays mod-free.
    public static class UiIcons
    {
        private static readonly ConcurrentDictionary<string, Func<UiIcon, string>> Drawers = new()
        {
            ["cancel"] = i => UiIcon.Svg($"<path d=\"M{i.Cx - i.R * 0.6f} {i.Cy - i.R * 0.6f}L{i.Cx + i.R * 0.6f} {i.Cy + i.R * 0.6f}M{i.Cx + i.R * 0.6f} {i.Cy - i.R * 0.6f}L{i.Cx - i.R * 0.6f} {i.Cy + i.R * 0.6f}\" stroke=\"{i.Color}\" stroke-width=\"2.5\"/>"),
            ["up"] = i => Arrow(i, -1),
            ["down"] = i => Arrow(i, 1),
            ["iconDown"] = i => Arrow(i, 1),
            ["portrait"] = i => UiIcon.Svg($"<circle cx=\"{i.Cx}\" cy=\"{i.Cy - i.R * 0.25f}\" r=\"{i.R * 0.45f}\" fill=\"#f2c9a0\" stroke=\"#5d6270\"/>") +
                UiIcon.Svg($"<path d=\"M{i.Cx - i.R * 0.8f} {i.Cy + i.R}Q{i.Cx} {i.Cy + i.R * 0.1f} {i.Cx + i.R * 0.8f} {i.Cy + i.R}Z\" fill=\"#4f7fb8\"/>")
        };

        // Adds or replaces the drawing for a sprite name. Safe to call more than once.
        public static void Register(string name, Func<UiIcon, string> draw) => Drawers[name] = draw;

        // Unknown sprites show as an outlined square, so missing drawings are easy to spot.
        internal static string Draw(string name, UiIcon icon) => Drawers.TryGetValue(name, out Func<UiIcon, string> draw)
            ? draw(icon)
            : UiIcon.Svg($"<rect x=\"{icon.Cx - icon.R * 0.7f}\" y=\"{icon.Cy - icon.R * 0.7f}\" width=\"{icon.R * 1.4f}\" height=\"{icon.R * 1.4f}\" fill=\"none\" stroke=\"{icon.Color}\"/>");

        private static string Arrow(UiIcon i, float direction)
        {
            float rx = i.Box.Width * 0.4f, ry = i.Box.Height * 0.4f;
            return UiIcon.Svg($"<path d=\"M{i.Cx - rx} {i.Cy - direction * ry}L{i.Cx} {i.Cy + direction * ry}L{i.Cx + rx} {i.Cy - direction * ry}Z\" fill=\"{i.Color}\"/>");
        }
    }
}
