using KMod;
using ModTests.Ui;
using PeterHan.PLib.UI;
using UnityEngine.UI;

namespace ModMenuOverride
{
    [Trait("Category", "UiPreview")]
    public sealed class ModMenuPreviewTests : IDisposable
    {
        // Roughly the width of the Mods screen's list.
        private const float ListWidth = 600;

        private readonly GameObject entries = new("EntryParent");
        private readonly ModsScreen screen;

        public ModMenuPreviewTests()
        {
            Global.Instance = new Global { modManager = new Manager { mods = new List<Mod>() } };
            ModMenuTabs.SetLocalTab(false);
            entries.AddComponent<Image>().color = PUITuning.Colors.DialogDarkBackground;
            entries.AddComponent<BoxLayoutGroup>().Direction = PanelDirection.Vertical;
            screen = new ModsScreen { entryParent = entries.transform };
        }

        public void Dispose()
        {
            ModMenuTabs.SetLocalTab(false);
            Global.Instance = null;
        }

        [Theory]
        [InlineData("subscribed", false)]
        [InlineData("local", true)]
        public void TabsFitAboveTheModList(string scenario, bool local)
        {
            ModMenuTabs.EnsureTabs(screen);
            if (local)
                Tab("LocalModsTab").GetComponent<KButton>().onClick();

            (UiNode root, UiReport report) = PLibPreview.Panel(entries, ListWidth);
            UiPreview.Save("ModMenuOverride", scenario, root, report);

            Assert.Empty(report.Problems);
            UiNode selected = root.Find(local ? "LocalModsTab" : "SubscribedModsTab");
            UiNode other = root.Find(local ? "SubscribedModsTab" : "LocalModsTab");
            Assert.Equal("#bddaff", selected.Fill);
            Assert.Equal("#000000", selected.Find("Text").TextColor);
            Assert.Equal("#3e4357", other.Fill);
        }

        private GameObject Tab(string name) =>
            entries.GetComponentsInChildren<KButton>(true).First(button => button.name == name).gameObject;
    }
}
