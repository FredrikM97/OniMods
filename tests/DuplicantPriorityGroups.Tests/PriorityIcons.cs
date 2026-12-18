using System.Text;
using ModTests.Ui;
using static ModTests.Ui.UiIcon;

// Stand-ins for the game sprites the priority screen uses.
internal static class PriorityIcons
{
    private static readonly string[] PrioritySprites =
    {
        "icon_priority_disabled", "icon_priority_down_2", "icon_priority_down",
        "icon_priority_flat", "icon_priority_up", "icon_priority_up_2"
    };

    internal static void Register()
    {
        UiIcons.Register("game_speed_play", i =>
            Svg($"<path d=\"M{i.Cx - i.R * 0.5f} {i.Cy - i.R * 0.7f}L{i.Cx + i.R * 0.6f} {i.Cy}L{i.Cx - i.R * 0.5f} {i.Cy + i.R * 0.7f}Z\" fill=\"{i.Color}\"/>"));
        UiIcons.Register("options", i =>
        {
            var svg = new StringBuilder();
            for (int n = -1; n <= 1; n++)
                svg.Append(Svg($"<circle cx=\"{i.Cx + n * i.R * 0.5f}\" cy=\"{i.Cy}\" r=\"{Math.Max(1.2f, i.R * 0.12f)}\" fill=\"{i.Color}\"/>"));
            return svg.ToString();
        });
        UiIcons.Register("cog", i =>
            Svg($"<circle cx=\"{i.Cx}\" cy=\"{i.Cy}\" r=\"{i.R * 0.45f}\" fill=\"none\" stroke=\"{i.Color}\" stroke-width=\"{i.R * 0.3f}\" stroke-dasharray=\"{i.R * 0.25f} {i.R * 0.2f}\"/>") +
            Svg($"<circle cx=\"{i.Cx}\" cy=\"{i.Cy}\" r=\"{i.R * 0.3f}\" fill=\"none\" stroke=\"{i.Color}\" stroke-width=\"{i.R * 0.15f}\"/>"));
        UiIcons.Register("planet", i =>
            Svg($"<circle cx=\"{i.Cx}\" cy=\"{i.Cy}\" r=\"{i.R * 0.9f}\" fill=\"#b98a4a\" stroke=\"#70542d\"/>") +
            Svg($"<path d=\"M{i.Cx - i.R * 0.8f} {i.Cy}h{i.R * 1.6f}\" stroke=\"#6fc3c9\" stroke-width=\"2\"/>"));
        UiIcons.Register("rocket", i =>
            Svg($"<path d=\"M{i.Cx} {i.Cy - i.R}L{i.Cx + i.R * 0.5f} {i.Cy + i.R * 0.6f}H{i.Cx - i.R * 0.5f}Z\" fill=\"#c9ced7\" stroke=\"#5d6270\"/>"));
        for (int value = 0; value < PrioritySprites.Length; value++)
        {
            int priority = value;
            UiIcons.Register(PrioritySprites[value], i => DrawPriority(priority, i));
        }
    }

    // 0 is disabled, 3 is neutral, and higher values point up.
    private static string DrawPriority(int value, UiIcon i)
    {
        float s = i.R * 0.5f;
        if (value == 3)
            return Svg($"<rect x=\"{i.Cx - s}\" y=\"{i.Cy - 2}\" width=\"{s * 2}\" height=\"4\" fill=\"{i.Color}\"/>");
        if (value == 0)
            return Svg($"<path d=\"M{i.Cx - s} {i.Cy - s}L{i.Cx + s} {i.Cy + s}M{i.Cx + s} {i.Cy - s}L{i.Cx - s} {i.Cy + s}\" stroke=\"{i.Color}\" stroke-width=\"1.5\"/>");
        float direction = value > 3 ? -1 : 1;
        int count = value == 1 || value == 5 ? 2 : 1;
        var svg = new StringBuilder();
        for (int n = 0; n < count; n++)
        {
            float y = i.Cy + (n * 7 - (count - 1) * 3.5f);
            svg.Append(Svg($"<path d=\"M{i.Cx - s} {y - direction * 4}L{i.Cx} {y + direction * 5}L{i.Cx + s} {y - direction * 4}Z\" fill=\"{i.Color}\"/>"));
        }
        return svg.ToString();
    }
}
