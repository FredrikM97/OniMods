using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantFootprints
{
    internal sealed class Controls
    {
        private const float RosterRefreshInterval = 5f;

        private sealed class Choice : IListableOption
        {
            internal int Value;
            internal string Text;
            public string GetProperName() => Text;
        }

        private readonly Overlay overlay;
        private readonly List<Choice> scopeChoices = Choices("Scope: Colony", "Scope: Individual");
        private readonly List<Choice> metricChoices = Choices("Traffic (crossings)", "Time on tiles (seconds)");
        private readonly List<Choice> scaleChoices = Choices("Per-view peak", "Shared colony peak");
        private readonly List<Choice> sortChoices = Choices("Name", "Moving time %", "Crossings");
        private GameObject root;
        private GameObject scope;
        private GameObject selectedName;
        private GameObject previous;
        private GameObject next;
        private GameObject locate;
        private Image selectedIcon;
        private bool searchPending;
        private float searchAt;
        private float nextRosterRefresh;
        private int rosterRevision = -1;
        private int worldId = -1;

        private static Sprite footprintIcon;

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
            if (worldId != ClusterManager.Instance.activeWorldId ||
                rosterRevision != Sampler.RosterRevision ||
                Time.unscaledTime >= nextRosterRefresh)
            {
                RefreshRoster();
                return;
            }
            if (searchPending && Time.unscaledTime >= searchAt)
            {
                ApplySearch();
                UpdateSelectionDisplay();
            }
        }

        internal void Pin(MinionIdentity identity)
        {
            int id = identity.GetComponent<KPrefabID>().InstanceID;
            Pin(Capture(id, identity, ClusterManager.Instance.activeWorldId,
                Model.Sort != RosterSort.Name));
        }

        private void Pin(RosterEntry entry)
        {
            Model.Select(entry);
            overlay.Individual = true;
            if (scope != null)
                PComboBox<Choice>.SetSelectedItem(scope, scopeChoices[1]);
            overlay.Invalidate();
            UpdateSelectionDisplay();
        }

        private void Build(GameObject parent)
        {
            var search = new PTextField("FootprintsSearch")
            {
                PlaceholderText = "Search duplicants",
                ToolTip = "Filter by name or current world. Previous and Next cycle matches without changing selection until pressed.",
                MinWidth = 180,
                MaxLength = 100,
                FlexSize = new Vector2(1, 0),
                OnTextChanged = (go, text) =>
                {
                    Model.Search = text.Trim();
                    searchPending = true;
                    searchAt = Time.unscaledTime + 0.2f;
                }
            }.SetKleiBlueStyle().AddOnRealize(go =>
            {
                TMP_InputField input = go.GetComponent<TMP_InputField>();
                if (input == null)
                    return;
                if (input.textComponent != null)
                    input.textComponent.color = Color.white;
                TMP_Text placeholder = input.placeholder as TMP_Text;
                if (placeholder != null)
                    placeholder.color = new Color32(220, 228, 240, 255);
            });

            var searchAndSort = Row("FootprintsSearchAndSort")
                .AddChild(search)
                .AddChild(Combo("FootprintsSort", sortChoices, 0,
                    value =>
                    {
                        Model.Sort = (RosterSort)value;
                        RefreshRoster();
                    },
                    tooltip: "Order matching duplicants by name, moving-time percentage, or tile crossings. Activity rankings refresh every five seconds.",
                    flexWidth: 0.4f));

            var portraitSlot = new PPanel("SelectedDuplicantPortrait")
            {
                FlexSize = Vector2.zero
            }.AddOnRealize(go =>
            {
                LayoutElement layout = go.GetComponent<LayoutElement>();
                if (layout == null)
                    layout = go.AddComponent<LayoutElement>();
                layout.minWidth = 36;
                layout.preferredWidth = 36;
                layout.minHeight = 36;
                layout.preferredHeight = 36;
                var iconObject = new GameObject("FootprintIcon", typeof(RectTransform), typeof(Image));
                iconObject.transform.SetParent(go.transform, false);
                RectTransform iconRect = iconObject.GetComponent<RectTransform>();
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = Vector2.zero;
                iconRect.offsetMax = Vector2.zero;
                selectedIcon = iconObject.GetComponent<Image>();
                selectedIcon.sprite = GetFootprintIcon();
                selectedIcon.preserveAspect = true;
                selectedIcon.raycastTarget = false;
                selectedIcon.enabled = false;
            });
            var selectedNameLabel = new PLabel("SelectedDuplicantName")
            {
                Text = "No Duplicant selected",
                TextStyle = PUITuning.Fonts.TextDarkStyle,
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go =>
            {
                selectedName = go;
                TMP_Text text = go.GetComponentInChildren<TMP_Text>();
                if (text != null)
                {
                    text.color = Color.white;
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    text.overflowMode = TextOverflowModes.Ellipsis;
                }
            });
            var selectedDuplicant = new PPanel("SelectedDuplicant")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 6,
                FlexSize = new Vector2(1, 0)
            }.AddChild(portraitSlot).AddChild(selectedNameLabel);
            var navigation = Row("FootprintsNavigation")
                .AddChild(Button("PreviousDuplicant", "<", () => Move(-1),
                    go => previous = go, "Previous matching Duplicant", 0))
                .AddChild(selectedDuplicant)
                .AddChild(Button("NextDuplicant", ">", () => Move(1),
                    go => next = go, "Next matching Duplicant", 0))
                .AddChild(Button("LocateDuplicant", "Locate", Locate,
                    go => locate = go, "Move the camera to this Duplicant, switching worlds if needed", 0));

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
                    go => scope = go,
                    "Show activity for the whole colony or only the selected Duplicant."))
                .AddChild(Combo("FootprintsMetric", metricChoices, overlay.TimeSpent ? 1 : 0,
                    value => { overlay.TimeSpent = value == 1; overlay.Invalidate(); },
                    tooltip: "Traffic counts tile crossings. Time on tiles shows one-second samples, refreshed every two seconds."))
                .AddChild(Combo("FootprintsScale", scaleChoices, overlay.SharedScale ? 1 : 0,
                    value => { overlay.SharedScale = value == 1; overlay.Invalidate(); },
                    tooltip: "Per-view peak scales each heatmap independently. Shared colony peak uses one maximum to compare duplicants."))
                .AddChild(searchAndSort)
                .AddChild(navigation)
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
            bool includeRankings = Model.Sort != RosterSort.Name;
            foreach (KeyValuePair<int, Sampler> sampler in Sampler.Live)
            {
                if (sampler.Value != null && sampler.Value.IsAlive)
                    entries.Add(Capture(sampler.Key, sampler.Value.Identity, worldId, includeRankings));
            }
            Model.Refresh(entries);
            searchPending = false;
            nextRosterRefresh = Time.unscaledTime + RosterRefreshInterval;
            UpdateSelectionDisplay();
            overlay.Invalidate();
        }

        private static RosterEntry Capture(int id, MinionIdentity identity, int viewedWorld,
            bool includeRankings)
        {
            int cell = Grid.PosToCell(identity);
            int world = Grid.IsValidCell(cell) ? Grid.WorldIdx[cell] : -1;
            FootprintsHistory history = FootprintsHistory.Instance;
            return new RosterEntry
            {
                Id = id,
                Name = identity.GetProperName(),
                WorldName = GetWorldName(world),
                Totals = includeRankings && history != null
                    ? history.Store.GetSummary(id, viewedWorld)
                    : default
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

        private void UpdateSelectionDisplay()
        {
            if (root == null)
                return;

            RosterEntry selected = Model.Selected;
            if (selectedName != null)
            {
                TMP_Text text = selectedName.GetComponentInChildren<TMP_Text>();
                if (text != null)
                    text.text = selected == null
                        ? "No Duplicant selected"
                        : selected.Name + " (" + selected.WorldName + ")";
            }
            if (selectedIcon != null)
                selectedIcon.enabled = selected != null;

            bool canNavigate = Model.Filtered.Count > 0;
            PButton.SetButtonEnabled(previous, canNavigate);
            PButton.SetButtonEnabled(next, canNavigate);
            Sampler sampler = null;
            bool canLocate = selected != null &&
                Sampler.Live.TryGetValue(selected.Id, out sampler) &&
                sampler != null && sampler.IsAlive;
            PButton.SetButtonEnabled(locate, canLocate);
        }

        private static Sprite GetFootprintIcon()
        {
            if (footprintIcon != null)
                return footprintIcon;

            const int size = 32;
            var pixels = new Color32[size * size];
            var outline = new Color32(42, 52, 68, 255);
            var orange = new Color32(249, 157, 72, 255);
            var highlight = new Color32(255, 215, 146, 255);

            void Fill(int left, int bottom, int right, int top, Color32 color)
            {
                for (int y = bottom; y < top; y++)
                {
                    for (int x = left; x < right; x++)
                        pixels[y * size + x] = color;
                }
            }

            void Footprint(int x, int y)
            {
                Fill(x + 3, y, x + 8, y + 3, outline);
                Fill(x + 2, y + 2, x + 9, y + 8, outline);
                Fill(x + 1, y + 7, x + 10, y + 12, outline);
                Fill(x + 4, y + 1, x + 7, y + 3, orange);
                Fill(x + 3, y + 3, x + 8, y + 8, orange);
                Fill(x + 2, y + 8, x + 9, y + 11, orange);
                Fill(x, y + 11, x + 3, y + 14, outline);
                Fill(x + 3, y + 13, x + 6, y + 16, outline);
                Fill(x + 6, y + 13, x + 9, y + 16, outline);
                Fill(x + 9, y + 11, x + 12, y + 14, outline);
                Fill(x + 1, y + 12, x + 3, y + 13, orange);
                Fill(x + 4, y + 14, x + 5, y + 15, orange);
                Fill(x + 7, y + 14, x + 8, y + 15, orange);
                Fill(x + 10, y + 12, x + 11, y + 13, orange);
                Fill(x + 5, y + 4, x + 6, y + 7, highlight);
            }

            Footprint(1, 1);
            Footprint(17, 14);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "DuplicantFootprintsIcon",
                filterMode = FilterMode.Point
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            footprintIcon = Sprite.Create(texture, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), 100f);
            footprintIcon.name = "DuplicantFootprintsIcon";
            return footprintIcon;
        }

        private void Move(int direction)
        {
            ApplySearch();
            if (Model.Filtered.Count == 0)
            {
                UpdateSelectionDisplay();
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
            System.Action<int> changed, System.Action<GameObject> realized = null,
            string tooltip = null, float flexWidth = 1f)
        {
            return new PComboBox<Choice>(name)
            {
                Content = choices,
                InitialItem = choices[initial],
                DynamicSize = true,
                FlexSize = new Vector2(flexWidth, 0),
                MaxRowsShown = 4,
                ToolTip = tooltip,
                OnOptionSelected = (go, choice) =>
                {
                    if (choice != null)
                        changed(choice.Value);
                }
            }.SetKleiBlueStyle().AddOnRealize(go => realized?.Invoke(go));
        }

        private static PButton Button(string name, string text, System.Action clicked,
            System.Action<GameObject> realized = null, string tooltip = null, float flexWidth = 1f)
        {
            return new PButton(name)
            {
                Text = text,
                ToolTip = tooltip,
                FlexSize = new Vector2(flexWidth, 0),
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
