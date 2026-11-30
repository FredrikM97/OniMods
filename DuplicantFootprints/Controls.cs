using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;

namespace DuplicantFootprints
{
    internal sealed class Controls
    {
        private sealed class Choice : IListableOption
        {
            internal int Value;
            internal string Text;
            public string GetProperName() => Text;
        }

        private sealed class RosterChoice : IListableOption
        {
            internal RosterEntry Entry;
            public string GetProperName() => Entry == null ? "Choose a Duplicant" :
                Entry.Name + " - " + Entry.WorldName + " (#" + Entry.Id + ")";
        }

        private readonly Overlay overlay;
        private readonly List<Choice> scopeChoices = Choices("Scope: Colony", "Scope: Individual");
        private readonly List<Choice> metricChoices = Choices("Heatmap: Traffic", "Heatmap: Time spent");
        private readonly List<Choice> scaleChoices = Choices("Scale: This view", "Scale: Shared colony peak");
        private readonly List<Choice> worldChoices = Choices("Roster: Viewed world", "Roster: All worlds");
        private GameObject root;
        private GameObject picker;
        private GameObject scope;
        private GameObject pageLabel;
        private GameObject previousPage;
        private GameObject nextPage;
        private GameObject previous;
        private GameObject next;
        private GameObject locate;
        private bool searchPending;
        private float searchAt;
        private int rosterRevision = -1;
        private int worldId = -1;
        private bool currentWorldOnly = true;

        internal RosterModel Model { get; } = new RosterModel();

        internal Controls(Overlay overlay)
        {
            this.overlay = overlay;
        }

        internal void Show(GameObject parent)
        {
            if (root == null)
                Build(parent);
            root.SetActive(true);
            RefreshRoster();
        }

        internal void Hide()
        {
            if (root != null)
                root.SetActive(false);
        }

        internal void Tick()
        {
            if (root == null || !root.activeInHierarchy)
                return;
            if (worldId != ClusterManager.Instance.activeWorldId || rosterRevision != Sampler.RosterRevision)
                RefreshRoster();
            else if (searchPending && Time.unscaledTime >= searchAt)
            {
                ApplySearch();
                RefreshPicker();
            }
        }

        internal void Pin(MinionIdentity identity)
        {
            int id = identity.GetComponent<KPrefabID>().InstanceID;
            Pin(Capture(id, identity, ClusterManager.Instance.activeWorldId));
        }

        private void Pin(RosterEntry entry)
        {
            Model.Select(entry);
            overlay.Individual = true;
            if (scope != null)
                PComboBox<Choice>.SetSelectedItem(scope, scopeChoices[1]);
            overlay.Invalidate();
            RefreshPicker();
        }

        private void Build(GameObject parent)
        {
            var search = new PTextField("FootprintsSearch")
            {
                PlaceholderText = "Search name or world",
                ToolTip = "Search without changing the pinned Duplicant. Rankings update with Refresh or a sort change.",
                MinWidth = 180,
                MaxLength = 100,
                FlexSize = new Vector2(1, 0),
                OnTextChanged = (go, text) =>
                {
                    Model.Search = text.Trim();
                    searchPending = true;
                    searchAt = Time.unscaledTime + 0.2f;
                }
            }.SetKleiBlueStyle();
            var rosterSlot = new PPanel("FootprintsPickerSlot")
            {
                Direction = PanelDirection.Vertical,
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go =>
            {
                picker = new PComboBox<RosterChoice>("FootprintsPicker")
                {
                    Content = new[] { new RosterChoice() },
                    DynamicSize = true,
                    FlexSize = new Vector2(1, 0)
                }.Build();
                picker.transform.SetParent(go.transform, false);
            });
            var pages = Row("FootprintsPages")
                .AddChild(Button("EarlierPage", "<", () => ChangePage(-1),
                    go => previousPage = go, "Previous page of matches"))
                .AddChild(new PLabel("FootprintsPageCount")
                {
                    Text = "No matches",
                    DynamicSize = true,
                    FlexSize = new Vector2(1, 0)
                }.AddOnRealize(go => pageLabel = go))
                .AddChild(Button("LaterPage", ">", () => ChangePage(1),
                    go => nextPage = go, "Next page of matches"));
            var navigation = Row("FootprintsNavigation")
                .AddChild(Button("PreviousDuplicant", "Previous", () => Move(-1),
                    go => previous = go, "Previous Duplicant in the filtered, sorted list"))
                .AddChild(Button("NextDuplicant", "Next", () => Move(1),
                    go => next = go, "Next Duplicant in the filtered, sorted list"))
                .AddChild(Button("LocateDuplicant", "Locate", Locate,
                    go => locate = go, "Move the camera to the pinned Duplicant, switching worlds if needed"));

            root = new PPanel("Controls")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 4,
                Margin = new RectOffset(4, 4, 4, 4),
                FlexSize = new Vector2(1, 0)
            }
                .AddChild(Combo("FootprintsScope", scopeChoices, overlay.Individual ? 1 : 0,
                    value => { overlay.Individual = value == 1; overlay.Invalidate(); },
                    go => scope = go))
                .AddChild(Combo("FootprintsMetric", metricChoices, overlay.TimeSpent ? 1 : 0,
                    value => { overlay.TimeSpent = value == 1; overlay.Invalidate(); }))
                .AddChild(Combo("FootprintsScale", scaleChoices, overlay.SharedScale ? 1 : 0,
                    value => { overlay.SharedScale = value == 1; overlay.Invalidate(); }))
                .AddChild(Combo("FootprintsWorlds", worldChoices, 0,
                    value => { currentWorldOnly = value == 0; Model.Page = 0; RefreshRoster(); }))
                .AddChild(search)
                .AddChild(Combo("FootprintsSort", Choices("Sort: Name", "Sort: Moving time %", "Sort: Crossings"), 0,
                    value => { Model.Sort = (RosterSort)value; Model.Page = 0; RefreshRoster(); }))
                .AddChild(rosterSlot).AddChild(pages).AddChild(navigation)
                .AddChild(Button("RefreshFootprintsRoster", "Refresh rankings", RefreshRoster, null,
                    "Update names, worlds, and rankings for the viewed world. Selection never moves the camera."))
                .Build();
            root.transform.SetParent(parent.transform, false);
            root.transform.SetAsFirstSibling();
        }

        private void RefreshRoster()
        {
            worldId = ClusterManager.Instance.activeWorldId;
            rosterRevision = Sampler.RosterRevision;
            var entries = new List<RosterEntry>(Sampler.Live.Count);
            FootprintsHistory.Instance?.Prune();
            foreach (KeyValuePair<int, Sampler> sampler in Sampler.Live)
            {
                if (sampler.Value != null && sampler.Value.IsAlive)
                    entries.Add(Capture(sampler.Key, sampler.Value.Identity, worldId));
            }
            Model.WorldFilter = currentWorldOnly ? (int?)worldId : null;
            Model.Refresh(entries);
            searchPending = false;
            RefreshPicker();
            overlay.Invalidate();
        }

        private static RosterEntry Capture(int id, MinionIdentity identity, int viewedWorld)
        {
            int cell = Grid.PosToCell(identity);
            int world = Grid.IsValidCell(cell) ? Grid.WorldIdx[cell] : -1;
            return new RosterEntry
            {
                Id = id,
                Name = identity.GetProperName(),
                WorldId = world,
                WorldName = GetWorldName(world),
                Totals = FootprintsHistory.Instance == null ? default :
                    FootprintsHistory.Instance.Store.GetSummary(id, viewedWorld)
            };
        }

        internal static string GetWorldName(int id)
        {
            WorldContainer world = ClusterManager.Instance.GetWorld(id);
            if (world == null)
                return "Unavailable world";
            AsteroidGridEntity asteroid = world.GetComponent<AsteroidGridEntity>();
            return asteroid == null ? world.GetProperName() : asteroid.Name;
        }

        private void RefreshPicker()
        {
            if (picker == null)
                return;
            var choices = new List<RosterChoice> { new RosterChoice() };
            RosterChoice selected = choices[0];
            foreach (RosterEntry entry in Model.GetPage())
            {
                var choice = new RosterChoice { Entry = entry };
                choices.Add(choice);
                if (Model.Selected != null && choice.Entry.Id == Model.Selected.Id)
                    selected = choice;
            }
            GameObject replacement = new PComboBox<RosterChoice>("FootprintsPicker")
            {
                Content = choices,
                InitialItem = selected,
                DynamicSize = true,
                FlexSize = new Vector2(1, 0),
                MaxRowsShown = 6,
                ToolTip = "Names and current worlds. Rankings use history in the viewed world; search and paging do not unpin the inspected Duplicant.",
                OnOptionSelected = (go, choice) =>
                {
                    if (choice?.Entry != null)
                        Pin(choice.Entry);
                }
            }.Build();
            replacement.transform.SetParent(picker.transform.parent, false);
            picker.SetActive(false);
            UnityEngine.Object.Destroy(picker);
            picker = replacement;
            pageLabel.GetComponentInChildren<LocText>().text = Model.Filtered.Count + " matches | " +
                (Model.Page + 1) + "/" + Model.PageCount;
            PButton.SetButtonEnabled(previousPage, Model.Page > 0);
            PButton.SetButtonEnabled(nextPage, Model.Page + 1 < Model.PageCount);
            PButton.SetButtonEnabled(previous, Model.Filtered.Count > 0);
            PButton.SetButtonEnabled(next, Model.Filtered.Count > 0);
            bool canLocate = Model.Selected != null &&
                Sampler.Live.TryGetValue(Model.Selected.Id, out Sampler sampler) &&
                sampler != null && sampler.IsAlive;
            PButton.SetButtonEnabled(locate, canLocate);
        }

        private void ChangePage(int direction)
        {
            ApplySearch();
            Model.Page = Math.Min(Math.Max(Model.Page + direction, 0), Model.PageCount - 1);
            RefreshPicker();
        }

        private void Move(int direction)
        {
            ApplySearch();
            if (Model.Filtered.Count == 0)
            {
                RefreshPicker();
                return;
            }
            Model.Move(direction);
            if (Model.Selected != null)
                Pin(Model.Selected);
        }

        private void ApplySearch()
        {
            if (!searchPending)
                return;
            searchPending = false;
            Model.Page = 0;
            Model.Filter();
        }

        private void Locate()
        {
            CameraController camera = CameraController.Instance;
            ClusterManager cluster = ClusterManager.Instance;
            if (Model.Selected == null ||
                !Sampler.Live.TryGetValue(Model.Selected.Id, out Sampler sampler) ||
                sampler == null || !sampler.IsAlive || camera == null || cluster == null)
            {
                Debug.LogWarning("[DuplicantFootprints] The pinned Duplicant, world manager, or camera is no longer available.");
                return;
            }
            int cell = Grid.PosToCell(sampler);
            if (!Grid.IsValidCell(cell) || cluster.GetWorld(Grid.WorldIdx[cell]) == null)
            {
                Debug.LogWarning("[DuplicantFootprints] Cannot locate the Duplicant outside an available world.");
                return;
            }
            int destinationWorld = Grid.WorldIdx[cell];
            if (cluster.activeWorldId == destinationWorld)
                camera.CameraGoTo(sampler.transform.position);
            else
                camera.ActiveWorldStarWipe(destinationWorld, sampler.transform.position, camera.OrthographicSize);
        }

        private static List<Choice> Choices(params string[] labels)
        {
            var result = new List<Choice>(labels.Length);
            for (int i = 0; i < labels.Length; i++)
                result.Add(new Choice { Value = i, Text = labels[i] });
            return result;
        }

        private static PComboBox<Choice> Combo(string name, List<Choice> choices, int initial,
            System.Action<int> changed, System.Action<GameObject> realized = null)
        {
            return new PComboBox<Choice>(name)
            {
                Content = choices,
                InitialItem = choices[initial],
                DynamicSize = true,
                FlexSize = new Vector2(1, 0),
                MaxRowsShown = 3,
                OnOptionSelected = (go, choice) =>
                {
                    if (choice != null)
                        changed(choice.Value);
                }
            }.AddOnRealize(go => realized?.Invoke(go));
        }

        private static PButton Button(string name, string text, System.Action clicked,
            System.Action<GameObject> realized = null, string tooltip = null)
        {
            return new PButton(name)
            {
                Text = text,
                ToolTip = tooltip,
                FlexSize = new Vector2(1, 0),
                OnClick = go => clicked()
            }.SetKleiBlueStyle().AddOnRealize(go => realized?.Invoke(go));
        }

        private static PPanel Row(string name)
        {
            return new PPanel(name)
            {
                Direction = PanelDirection.Horizontal,
                Spacing = 4,
                FlexSize = new Vector2(1, 0)
            };
        }
    }
}
