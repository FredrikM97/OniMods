using ModTests.Ui;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    [Trait("Category", "UiPreview")]
    public sealed class SuitNetworksPreviewTests : IDisposable
    {
        private static readonly string[] Names =
        {
            "Ada", "Burt", "Meep", "Bubbles", "Stinky", "Nisbet", "Otto", "Liam",
            "Jean", "Marie", "Rowan", "Turner"
        };

        private readonly List<GameObject> docks = new();
        private int nextDuplicant = 1;

        public SuitNetworksPreviewTests()
        {
            SuitNetworkManager.Clear();
            SuitNetworkManagerDialog.Reset();
            SuitDockAssignment.Reset();
            Components.MinionAssignablesProxy.Items.Clear();
            PDialog.Shown.Clear();
            var portrait = new GameObject("MinionPortrait") { activeSelf = false };
            portrait.AddComponent<CrewPortrait>();
            Assets.UIPrefabs.TableScreenWidgets.MinionPortrait = portrait;
            Grid.WorldIdx = new byte[Grid.WidthInCells * 64];
            var world = new GameObject("Terra").AddComponent<WorldContainer>();
            world.gameObject.AddComponent<AsteroidGridEntity>().Name = "Terra";
            ClusterManager.Instance = new ClusterManager();
            ClusterManager.Instance.Worlds[0] = world;
        }

        public void Dispose()
        {
            foreach (SuitDockAssignment dock in SuitDockAssignment.SpawnedDocks.ToArray())
                dock.TestCleanUp();
            SuitDockAssignment.Reset();
            SuitNetworkManager.Clear();
            SuitNetworkManagerDialog.Reset();
            Components.MinionAssignablesProxy.Items.Clear();
            PDialog.Shown.Clear();
            ClusterManager.Instance = null;
            Grid.WorldIdx = null;
        }

        [Fact]
        public void DuplicantListFitsInsideTheDialog()
        {
            SuitNetwork miners = Groups("Miners", "Farmers");
            AddDuplicants(Names);
            SuitNetworkManager.Instance.SetOverride(miners.Id, DuplicantId(2), SuitPermission.Allow);

            (UiNode root, UiReport report) = Render("duplicants", Open(miners));

            Assert.Empty(report.Problems);
            Assert.NotNull(root.Descendants().FirstOrDefault(node => node.Name == "Scrollbar"));
            Assert.Equal("ALLOW", root.Find("DuplicantAccess_" + DuplicantId(2)).Find("Text").Text);
        }

        [Fact]
        public void ScrolledPortraitsStayInsideTheList()
        {
            SuitNetwork miners = Groups("Miners");
            AddDuplicants(Names);

            (UiNode root, UiReport report) = Render("duplicants-scrolled", Open(miners),
                new Dictionary<string, float> { ["DuplicantsScroll"] = 0.5f });

            Assert.Empty(report.Problems);
            UiNode viewport = root.Find("DuplicantsScroll").Find("Viewport");
            Assert.True(viewport.ScrollOffset > 0);
            Assert.Contains(root.Descendants(), node => node.Icon == "portrait" && node.Box.Y < viewport.Box.Y);
        }

        [Fact]
        public void DockListFitsInsideTheDialog()
        {
            SuitNetwork miners = Groups("Miners", "Farmers");
            AddDock(miners, "Atmo", 12, 30);
            AddDock(miners, "Jet", 40, 31);
            AddDock(miners, "Lead", 7, 18);
            AddDuplicants(Names.Take(3));
            GameObject dialog = Open(miners);
            Click(dialog, "GroupDetailsToggle");

            (UiNode root, UiReport report) = Render("docks", dialog);

            Assert.Empty(report.Problems);
            Assert.Equal("Duplicants", root.Find("GroupDetailsToggle").Find("Text").Text);
            Assert.Equal("Miners (3)", root.Descendants().First(node => node.Name == "Network_" + miners.Id)
                .Find("Text").Text);
        }

        [Fact]
        public void EmptyDialogShowsTheCreateHint()
        {
            (UiNode root, UiReport report) = Render("no-groups", Open(null));

            Assert.Empty(report.Problems);
            Assert.Equal("No groups yet.", root.Find("EmptyListMessage").Find("Text").Text);
            Assert.DoesNotContain(root.Descendants(), node => node.Name == "GroupDetailsToggle");
        }

        [Fact]
        public void RenameFieldReplacesTheSelectedRow()
        {
            SuitNetwork miners = Groups("Miners", "Farmers");
            AddDuplicants(Names.Take(4));
            GameObject dialog = Open(miners);
            Click(dialog, "RenameNetwork");

            (UiNode root, UiReport report) = Render("rename", dialog);

            Assert.Empty(report.Problems);
            Assert.Equal("Miners", root.Find("RenameNetwork_" + miners.Id).Find("Text").Text);
        }

        [Fact]
        public void SearchWithoutMatchesSaysSo()
        {
            SuitNetwork miners = Groups("Miners");
            AddDuplicants(Names.Take(4));
            GameObject dialog = Open(miners);
            Find(dialog, "DuplicantSearch").GetComponent<TMP_InputField>().Type("zzz");

            (UiNode root, UiReport report) = Render("search-no-match", dialog);

            Assert.Empty(report.Problems);
            Assert.Equal("No duplicants match this search.", root.Find("EmptyDuplicantsMessage").Find("Text").Text);
        }

        [Fact]
        public void LongNamesStayInsideTheirRows()
        {
            SuitNetwork group = Groups("Atmo suits for the deep oil biome miners");
            AddDuplicants(new[] { "Ada", "A duplicant with an extremely long custom name" });

            (_, UiReport report) = Render("long-names", Open(group));

            Assert.Empty(report.Problems);
            Assert.Contains(report.Notes, note => note.Contains("Atmo suits"));
            Assert.Contains(report.Notes, note => note.Contains("extremely long"));
        }

        [Fact]
        public void SearchFieldIsLightWithADarkBorder()
        {
            (UiNode root, _) = PLibPreview.Dialog(Open(Groups("Miners")));

            UiNode search = root.Find("DuplicantSearch");
            Assert.Equal("#505e74", search.Fill);
            Assert.Equal("#b3bfcf", search.Children[0].Fill);
        }

        [Fact]
        public void PanelScrollSurfaceIsNotALayoutRow()
        {
            GameObject dialog = Open(Groups("Miners"));

            GameObject surface = Find(dialog, "PanelScrollSurface");

            Assert.True(surface.GetComponent<LayoutElement>().ignoreLayout);
        }

        private static SuitNetwork Groups(params string[] names)
        {
            return names.Select(SuitNetworkManager.Instance.Create).ToList()[0];
        }

        private void AddDuplicants(IEnumerable<string> names)
        {
            foreach (string name in names)
            {
                var target = new GameObject(name);
                target.AddComponent<KPrefabID>().InstanceID = nextDuplicant++;
                var proxy = new GameObject(name + "Proxy").AddComponent<MinionAssignablesProxy>();
                proxy.ProperName = name;
                proxy.Target = target;
                Components.MinionAssignablesProxy.Items.Add(proxy);
            }
        }

        private static string DuplicantId(int instanceId) => SuitNetworkRules.GetDuplicantId(instanceId);

        private void AddDock(SuitNetwork group, string suitType, int x, int y)
        {
            var locker = new SuitLocker();
            var assignment = new SuitDockAssignment();
            locker.gameObject.SetComponent(assignment);
            locker.transform.position = new Vector3(x, y, 0);
            assignment.SetSuitType(suitType);
            assignment.SetGroup(group.Id);
            assignment.TestSpawn();
            docks.Add(locker.gameObject);
        }

        private static GameObject Open(SuitNetwork selected)
        {
            SuitNetworkManagerDialog.Toggle(selected?.Id, () => { });
            return PDialog.Shown.Last();
        }

        private static void Click(GameObject dialog, string name) => Find(dialog, name).GetComponent<KButton>().Click();

        private static GameObject Find(GameObject root, string name)
        {
            if (root.name == name)
                return root;
            foreach (Transform child in root.transform)
                if (Find(child.gameObject, name) is { } found)
                    return found;
            return null;
        }

        [Theory]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        [InlineData(false, false, false)]
        public void PortraitNeedsAStencilMaskOnlyInsideAScrollPane(bool scrolls, bool masked, bool reported)
        {
            var slot = new PPanel("Slot").AddOnRealize(go => go.AddComponent<CrewPortrait>());
            GameObject panel = scrolls
                ? new PScrollPane("Scroll") { Child = slot, ScrollVertical = true }.Build()
                : slot.Build();
            if (masked)
                panel.GetComponent<ScrollRect>().viewport.gameObject.AddComponent<Mask>();

            (_, UiReport report) = PLibPreview.Panel(panel, 100);

            Assert.Equal(reported, report.Problems.Any(problem => problem.Contains("stencil Mask")));
        }

        private static (UiNode Root, UiReport Report) Render(string scenario, GameObject dialog,
            Dictionary<string, float> scroll = null)
        {
            (UiNode root, UiReport report) = PLibPreview.Dialog(dialog, scroll);
            UiPreview.Save("SuitNetworks", scenario, root, report);
            return (root, report);
        }
    }
}
