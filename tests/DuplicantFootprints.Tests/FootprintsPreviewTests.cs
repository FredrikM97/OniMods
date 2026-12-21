using ModTests.Ui;
using PeterHan.PLib.UI;
using UnityEngine.UI;

namespace DuplicantFootprints
{
    [Trait("Category", "UiPreview")]
    public sealed class FootprintsPreviewTests : IDisposable
    {
        // The overlay legend is about this wide; the controls sit at the top of it.
        private const float LegendWidth = 300;

        private readonly Controls controls = new(new Overlay());
        private readonly GameObject legend = new("OverlayLegend");

        public FootprintsPreviewTests()
        {
            Sampler.Reset();
            Grid.Cells.Clear();
            Array.Clear(Grid.WorldIdx);
            var world = new GameObject("Terra").AddComponent<WorldContainer>();
            world.gameObject.AddComponent<AsteroidGridEntity>().Name = "Terra";
            ClusterManager.Instance = new ClusterManager();
            ClusterManager.Instance.Worlds[0] = world;
            var portrait = new GameObject("MinionPortrait") { activeSelf = false };
            Resources.Loaded.Add(portrait.AddComponent<CrewPortrait>());
            Controls.ResetPortraitPrefab();
            legend.AddComponent<Image>().color = new Color(0.188f, 0.196f, 0.243f);
            legend.AddComponent<BoxLayoutGroup>().Direction = PanelDirection.Vertical;
        }

        public void Dispose()
        {
            Sampler.Reset();
            Grid.Cells.Clear();
            Resources.Loaded.Clear();
            Controls.ResetPortraitPrefab();
            ClusterManager.Instance = null;
        }

        [Fact]
        public void PreviewPreservesTextWeightWithoutChangingTheSharedFontFamily()
        {
            var panel = new PPanel("Styles")
                .AddChild(new PLabel("Normal") { Text = "Normal" })
                .AddChild(new PLabel("Bold")
                {
                    Text = "Bold",
                    TextStyle = new TextStyleSetting
                    {
                        fontSize = UiTypography.BodySize,
                        textColor = Color.white,
                        style = TMPro.FontStyles.Bold
                    }
                }).Build();
            (UiNode root, UiReport report) = PLibPreview.Panel(panel);

            string svg = UiPreview.Svg(root, report);

            Assert.False(root.Find("Normal").Find("Text").Bold);
            Assert.True(root.Find("Bold").Find("Text").Bold);
            Assert.Contains("font-weight=\"normal\"", svg);
            Assert.Contains("font-weight=\"bold\"", svg);
            Assert.Contains("font-family=\"" + UiTypography.FontFamily + "\"", svg);
        }

        [Fact]
        public void EmptyColonyDisablesNavigation()
        {
            controls.Show(legend);

            (UiNode root, UiReport report) = Render("empty", LegendWidth);

            Assert.Empty(report.Problems);
            Assert.Equal("No Duplicant selected", root.Find("SelectedDuplicantName").Find("Text").Text);
            Assert.Equal("Scope: Colony", root.Find("FootprintsScope").Find("SelectedItem").Text);
            Assert.Null(root.Find("SelectedDuplicantPortrait").Descendants().FirstOrDefault(node => node.Icon == "portrait"));
        }

        [Fact]
        public void PinnedDuplicantShowsPortraitAndName()
        {
            MinionIdentity pinned = AddDuplicant(1, "Ada");
            AddDuplicant(2, "Burt");
            controls.Show(legend);
            controls.Pin(pinned);

            (UiNode root, UiReport report) = Render("pinned", LegendWidth);

            Assert.Empty(report.Problems);
            Assert.Equal("Scope: Individual", root.Find("FootprintsScope").Find("SelectedItem").Text);
            Assert.Equal("Ada (Terra)", root.Find("SelectedDuplicantName").Find("Text").Text);
            Assert.Equal("#3e4357", root.Find("NextDuplicant").Fill);
            UiNode slot = root.Find("SelectedDuplicantPortrait");
            UiNode portrait = Assert.Single(slot.Descendants(), node => node.Icon == "portrait");
            Assert.True(slot.Box.Contains(portrait.Box));
        }

        [Fact]
        public void LongNameIsCutInsideANarrowLegend()
        {
            MinionIdentity pinned = AddDuplicant(1, "Bartholomew the Exceptionally Long Named");
            controls.Show(legend);
            controls.Pin(pinned);

            (UiNode root, UiReport report) = Render("long-name-narrow", 240);

            Assert.Empty(report.Problems);
            UiNode name = root.Find("SelectedDuplicantName");
            UiNode text = name.Find("Text");
            Assert.True(root.Find("Controls").Box.Contains(name.Box));
            Assert.True(name.Box.Contains(text.Box));
            Assert.True(text.Ellipsis);
        }

        private MinionIdentity AddDuplicant(int id, string name)
        {
            var sampler = new Sampler();
            sampler.gameObject.SetComponent(new KPrefabID { InstanceID = id });
            MinionIdentity identity = sampler.gameObject.AddComponent<MinionIdentity>();
            identity.Name = name;
            sampler.TestSpawn();
            return identity;
        }

        private (UiNode Root, UiReport Report) Render(string scenario, float width)
        {
            (UiNode root, UiReport report) = PLibPreview.Panel(legend, width);
            UiPreview.Save("DuplicantFootprints", scenario, root, report);
            return (root, report);
        }
    }
}
