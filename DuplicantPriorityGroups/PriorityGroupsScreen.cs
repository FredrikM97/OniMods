using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantPriorityGroups
{
    internal sealed partial class PriorityGroupsScreen : MonoBehaviour
    {
        internal const string NamesColumn = "Names";
        internal const string PortraitColumn = "Portrait";
        // Matches the grey of the game's column header band.
        internal static readonly Color GroupRowColor = new Color(0.58f, 0.592f, 0.624f, 1f);
        internal static readonly Color ArrowColor = new Color(0.165f, 0.176f, 0.227f, 1f);
        // Space above every group, so collapsed groups are easy to tell apart.
        internal const float GroupGap = 4;
        internal const float ToolbarGap = 6f;
        private const float LocationRefreshSeconds = 1f;

        private JobsTableScreen screen;
        private Dictionary<string, TableColumn> columns;
        private TableColumn namesColumn;
        private readonly Dictionary<string, GroupHeader> headers = new Dictionary<string, GroupHeader>();
        private readonly Dictionary<TableRow, GroupHeader> rowHeaders = new Dictionary<TableRow, GroupHeader>();
        private readonly List<int> worldOrder = new List<int>();
        private readonly HashSet<int> shownWorlds = new HashSet<int>();
        private readonly List<PriorityGroup> sectionGroups = new List<PriorityGroup>();
        private readonly Dictionary<string, float> columnWidths = new Dictionary<string, float>();
        private readonly Dictionary<string, List<TableRow>> groupedRows =
            new Dictionary<string, List<TableRow>>();
        private readonly HashSet<string> currentKeys = new HashSet<string>();
        private readonly List<PriorityGroup> orderedGroups = new List<PriorityGroup>();
        private readonly List<Transform> orderedChildren = new List<Transform>();
        private readonly List<string> obsoleteHeaders = new List<string>();
        private float rowSpacing;
        private TableRow columnReference;
        private HorizontalLayoutGroup referenceLayout;
        private RectOffset measuredPadding;
        private bool columnsChanged;
        private Comparison<IAssignableIdentity> comparison;
        private bool reversed;
        private PriorityScreenExpansion expansion;
        private GameObject expandButton;
        private RectTransform toolbar;
        private float nextLocationRefresh;
        internal PriorityGroupDragSource ActiveDrag;
        private Vector2 toolbarPosition = new Vector2(float.NaN, float.NaN);
        private static List<Sprite> prioritySprites;
        private static ColorStyleSetting flatStyle;
        private static ColorStyleSetting rowStyle;

        // The parts of a group header that change after it is built.
        private sealed class GroupHeader
        {
            internal PriorityGroup Group;
            internal string Key;
            internal int WorldId;
            internal GameObject Root;
            internal GameObject Gap;
            internal GameObject Name;
            internal GameObject NameField;
            internal GameObject MoveButton;
            internal GameObject DeleteButton;
            internal Transform CollapseArrow;
            internal ToolTip DropTip;
            internal HorizontalLayoutGroup Layout;
            internal readonly Dictionary<string, LayoutElement> Columns = new Dictionary<string, LayoutElement>();
            internal readonly List<HeaderCell> Cells = new List<HeaderCell>();
            internal string ShownName;
            internal bool HasCollapsedState;
            internal bool Collapsed;
        }

        // Remembers what a group priority cell shows, so unchanged cells are not redrawn.
        private sealed class HeaderCell
        {
            internal ChoreGroup Chore;
            internal OptionSelector Selector;
            internal ToolTip[] Tips;
            internal int ShownValue = -1;
            internal string ShownGroupName;
        }

        internal static ColorStyleSetting FlatStyle => flatStyle ?? (flatStyle = Style(
            new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.15f), new Color(1f, 1f, 1f, 0.25f)));

        internal void Initialize(JobsTableScreen target, Dictionary<string, TableColumn> tableColumns)
        {
            if (screen != null)
                return;
            if (!tableColumns.TryGetValue(NamesColumn, out TableColumn names))
                throw new InvalidOperationException("The priorities screen has no Names column.");
            screen = target;
            columns = tableColumns;
            namesColumn = names;
            // No extra column: the game's columns keep their full width.
            Action<IAssignableIdentity, GameObject> loadName = names.on_load_action;
            names.on_load_action = (identity, widget) =>
            {
                loadName?.Invoke(identity, widget);
                LoadMember(RowOf(widget), identity, widget);
            };
            if (screen.CloseButton == null)
                throw new InvalidOperationException("The priorities screen has no close button.");
            BuildToolbar();
            ScrollRect scroll = screen.scroll_content_transform.GetComponentInParent<ScrollRect>();
            if (scroll == null)
                throw new InvalidOperationException("The priorities screen has no scroll viewport.");
            GameObject viewport = (scroll.viewport ?? (RectTransform)scroll.transform).gameObject;
            viewport.AddOrGet<RectMask2D>().enabled = true;
            // Animated duplicant portraits use stencil clipping rather than RectMask2D.
            Image maskImage = viewport.AddOrGet<Image>();
            maskImage.color = Color.white;
            maskImage.raycastTarget = false;
            maskImage.enabled = true;
            Mask mask = viewport.AddOrGet<Mask>();
            mask.showMaskGraphic = false;
            mask.enabled = true;
            expansion = new PriorityScreenExpansion(screen);
        }

        private void BuildToolbar()
        {
            var panel = new PPanel("PriorityGroupsToolbar")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                // The same gap as to the close button, so the title bar controls are evenly spaced.
                Spacing = (int)ToolbarGap
            };
            panel.AddChild(Button("CreateGroup", "New Group", "Create a group with a shared priority preset on the planet you are viewing.",
                _ => CreateGroup()));
            panel.AddChild(Button("ExpandPriorities", "Expand", "Show a larger priorities window.", _ =>
            {
                expansion.Toggle();
                SetText(expandButton, expansion.Expanded ? "Restore Size" : "Expand");
                RefreshColumnLayout();
            }).AddOnRealize(go => expandButton = go));
            GameObject host = panel.Build();
            host.transform.SetParent(screen.CloseButton.transform.parent, false);
            host.AddOrGet<LayoutElement>().ignoreLayout = true;
            ContentSizeFitter fitter = host.AddOrGet<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            toolbar = (RectTransform)host.transform;
            PlaceToolbar();
        }

        internal void Arrange(Comparison<IAssignableIdentity> sort, bool reverse)
        {
            comparison = sort;
            reversed = reverse;
            PriorityGroupsData data = PriorityGroupsData.Instance;
            if (data == null)
                throw new InvalidOperationException("Priority groups save data is missing.");
            PriorityGroupState state = data.State;
            bool clustered = Clustered;
            int first = FirstWorld();
            state.PlaceUnplaced(first);
            ForgetRemovedMembers();
            worldOrder.Clear();
            if (clustered)
            {
                worldOrder.AddRange(ClusterManager.Instance.GetWorldIDsSorted());
                if (!worldOrder.Contains(TransitWorld))
                    worldOrder.Add(TransitWorld);
            }
            else
                worldOrder.Add(first);
            if (!worldOrder.Contains(first))
                worldOrder.Insert(0, first);
            state.CopyDisplayOrder(orderedGroups);
            foreach (List<TableRow> rows in groupedRows.Values)
                rows.Clear();
            foreach (TableRow row in screen.all_sortable_rows)
            {
                string groupId = state.GroupFor(MemberId(row));
                RowsFor(groupId == PriorityGroupState.DefaultId
                    ? DefaultKey(DefaultSection(row, clustered, first)) : groupId).Add(row);
            }

            MeasureColumns();
            bool layoutChanged = false;
            // The game's New Duplicants row stays at the top and only affects new arrivals.
            foreach (TableRow row in screen.rows)
                if (row.rowType == TableRow.RowType.Default && !row.gameObject.activeSelf)
                {
                    row.gameObject.SetActive(true);
                    layoutChanged = true;
                }
            screen.all_sortable_rows.Clear();
            orderedChildren.Clear();
            rowHeaders.Clear();
            currentKeys.Clear();
            shownWorlds.Clear();
            PriorityGroup ungrouped = state.Get(PriorityGroupState.DefaultId);
            foreach (int world in worldOrder)
            {
                sectionGroups.Clear();
                foreach (PriorityGroup group in orderedGroups)
                    if (group != ungrouped && GroupSection(group, clustered, first) == world)
                        sectionGroups.Add(group);
                List<TableRow> loose = RowsFor(DefaultKey(world));
                int listed = loose.Count;
                foreach (PriorityGroup group in sectionGroups)
                    listed += RowsFor(group.Id).Count;
                if (clustered && sectionGroups.Count == 0 && loose.Count == 0)
                    continue;
                shownWorlds.Add(world);
                if (clustered && screen.worldDividers.TryGetValue(world, out GameObject divider))
                {
                    if (!divider.activeSelf)
                    {
                        divider.SetActive(true);
                        layoutChanged = true;
                    }
                    GameObject nobody = NobodyRow(divider);
                    if (nobody != null && nobody.activeSelf != (listed == 0))
                        nobody.SetActive(listed == 0);
                    orderedChildren.Add(divider.transform);
                }
                layoutChanged |= AddSection(ungrouped, DefaultKey(world), world, loose,
                    state.CollapsedDefaults.Contains(world), clustered);
                foreach (PriorityGroup group in sectionGroups)
                    layoutChanged |= AddSection(group, group.Id, world, RowsFor(group.Id), group.Collapsed, clustered);
            }
            foreach (KeyValuePair<int, GameObject> divider in screen.worldDividers)
                if (divider.Value.activeSelf && !(clustered && shownWorlds.Contains(divider.Key)))
                {
                    divider.Value.SetActive(false);
                    layoutChanged = true;
                }
            layoutChanged |= RemoveObsoleteHeaders();
            layoutChanged |= PlaceInOrder(screen.scroll_content_transform, orderedChildren);
            RefreshPresets();
            ShowMoveButtons();
            if (layoutChanged)
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)screen.scroll_content_transform);
        }

        private bool AddSection(PriorityGroup group, string key, int world, List<TableRow> rows, bool collapsed,
            bool clustered)
        {
            bool changed = false;
            SortIfNeeded(rows);
            currentKeys.Add(key);
            if (!headers.TryGetValue(key, out GroupHeader header))
            {
                header = BuildHeader(group, key, world);
                headers.Add(key, header);
                changed = true;
            }
            header.Group = group;
            if (group.Name != header.ShownName)
            {
                SetText(header.Name, group.Name);
                header.DropTip.SetSimpleTooltip(group.Id == PriorityGroupState.DefaultId
                    ? "Duplicants here who are not in a group. Drop or move a duplicant here to take them " +
                        "out of their group; they keep their current priorities."
                    : "Drag a duplicant here, or click a duplicant and then Move, to add them to " +
                        group.Name + ".");
                header.ShownName = group.Name;
                changed = true;
            }
            if (!header.HasCollapsedState || header.Collapsed != collapsed)
            {
                header.CollapseArrow.localEulerAngles = new Vector3(0, 0, collapsed ? 0 : -90);
                header.HasCollapsedState = true;
                header.Collapsed = collapsed;
            }
            changed |= SizeHeader(header);
            orderedChildren.Add(header.Gap.transform);
            orderedChildren.Add(header.Root.transform);
            foreach (TableRow row in rows)
            {
                if (row.gameObject.activeSelf == collapsed)
                {
                    row.gameObject.SetActive(!collapsed);
                    changed = true;
                }
                rowHeaders[row] = header;
                orderedChildren.Add(row.transform);
                screen.all_sortable_rows.Add(row);
                if (members.TryGetValue(row, out GroupMemberInfo info))
                    ShowAway(info, world, clustered);
            }
            return changed;
        }

        private static string DefaultKey(int world)
        {
            return PriorityGroupState.DefaultId + "@" + world;
        }

        private List<TableRow> RowsFor(string key)
        {
            if (!groupedRows.TryGetValue(key, out List<TableRow> rows))
            {
                rows = new List<TableRow>();
                groupedRows.Add(key, rows);
            }
            return rows;
        }

        private int GroupSection(PriorityGroup group, bool clustered, int first)
        {
            return clustered && worldOrder.Contains(group.WorldId) ? group.WorldId : first;
        }

        // Duplicants without a group are listed where they are now.
        private int DefaultSection(TableRow row, bool clustered, int first)
        {
            if (!clustered)
                return first;
            int world = members.TryGetValue(row, out GroupMemberInfo info) ? info.WorldId : first;
            return worldOrder.Contains(world) ? world : first;
        }

        private void ToggleCollapsed(GroupHeader header)
        {
            if (header.Group.Id == PriorityGroupState.DefaultId)
            {
                HashSet<int> collapsed = PriorityGroupsData.Instance.State.CollapsedDefaults;
                if (!collapsed.Remove(header.WorldId))
                    collapsed.Add(header.WorldId);
            }
            else
                header.Group.Collapsed = !header.Group.Collapsed;
            Arrange(comparison, reversed);
        }

        // Moves rows to the end in the given order, unless they are already there.
        private static bool PlaceInOrder(Transform parent, List<Transform> order)
        {
            int start = parent.childCount - order.Count;
            bool placed = start >= 0;
            for (int i = 0; placed && i < order.Count; i++)
                placed = parent.GetChild(start + i) == order[i];
            if (placed)
                return false;
            foreach (Transform child in order)
                child.SetAsLastSibling();
            return true;
        }

        private int CompareRows(TableRow a, TableRow b)
        {
            int result = comparison == null
                ? string.Compare(a.GetIdentity().GetProperName(), b.GetIdentity().GetProperName(),
                    StringComparison.CurrentCulture)
                : comparison(a.GetIdentity(), b.GetIdentity());
            return reversed ? -Math.Sign(result) : result;
        }

        private void SortIfNeeded(List<TableRow> rows)
        {
            for (int i = 1; i < rows.Count; i++)
                if (CompareRows(rows[i - 1], rows[i]) > 0)
                {
                    rows.Sort(CompareRows);
                    return;
                }
        }

        private bool RemoveObsoleteHeaders()
        {
            obsoleteHeaders.Clear();
            foreach (KeyValuePair<string, GroupHeader> header in headers)
                if (!currentKeys.Contains(header.Key))
                    obsoleteHeaders.Add(header.Key);
            foreach (string id in obsoleteHeaders)
            {
                CancelGroupRename(headers[id]);
                foreach (GameObject part in new[] { headers[id].Gap, headers[id].Root })
                {
                    part.SetActive(false);
                    Destroy(part);
                }
                headers.Remove(id);
                groupedRows.Remove(id);
            }
            return obsoleteHeaders.Count > 0;
        }

        // Runs every second, so it only touches cells whose value or group name changed.
        private void RefreshPresets()
        {
            foreach (GroupHeader header in headers.Values)
            {
                PriorityGroup group = header.Group;
                foreach (HeaderCell cell in header.Cells)
                {
                    int value = PriorityGroupsData.PriorityFor(group, cell.Chore);
                    if (value == cell.ShownValue && group.Name == cell.ShownGroupName)
                        continue;
                    ShowPreset(cell, group, value);
                }
            }
        }

        private static void ShowPreset(HeaderCell cell, PriorityGroup group, int value)
        {
            List<JobsTableScreen.PriorityInfo> infos = JobsTableScreen.priorityInfo;
            if (prioritySprites == null)
                prioritySprites = infos.ConvertAll(info => info.sprite);
            int index = infos.FindIndex(info => info.priority == value);
            cell.Selector.ConfigureItem(false, new OptionSelector.DisplayOptionInfo
            {
                fgOptions = prioritySprites,
                fgIndex = index,
                fillColour = GlobalAssets.Instance.colorSet.PrioritiesNeutralColor
            });
            string text = group.Name + ": " + cell.Chore.Name + "\n" + infos[index].name +
                "\nLeft-click to raise; right-click to lower. Changes apply to every member.";
            foreach (ToolTip tooltip in cell.Tips)
                tooltip.SetSimpleTooltip(text);
            cell.ShownValue = value;
            cell.ShownGroupName = group.Name;
        }

        private GroupHeader BuildHeader(PriorityGroup group, string key, int world)
        {
            var header = new GroupHeader
            {
                Group = group,
                Key = key,
                WorldId = world,
                Root = Util.KInstantiateUI(screen.prefab_row_empty, screen.scroll_content_transform.gameObject, true)
            };
            bool ungrouped = group.Id == PriorityGroupState.DefaultId;
            GameObject root = header.Root;
            root.name = "PriorityGroup_" + key;
            header.Gap = new GameObject("PriorityGroupGap_" + key, typeof(RectTransform));
            header.Gap.transform.SetParent(screen.scroll_content_transform, false);
            LayoutElement gapSize = header.Gap.AddComponent<LayoutElement>();
            gapSize.minHeight = gapSize.preferredHeight = GroupGap;
            gapSize.flexibleHeight = 0;
            foreach (KeyValuePair<string, TableColumn> entry in columns)
            {
                TableColumn column = entry.Value;
                GameObject cell;
                // Default lists duplicants without a group, so it has no shared priorities to edit.
                if (ungrouped && (column is PrioritizeRowTableColumn || column is PrioritizationGroupTableColumn))
                    cell = new GameObject(entry.Key, typeof(RectTransform));
                else if (column is PrioritizeRowTableColumn)
                {
                    var rowControls = new PrioritizeRowTableColumn(null,
                        (_, delta) => ChangeGroupPriorities(group, delta),
                        (_, delta) => (delta > 0 ? "Raise" : "Lower") +
                            " all chore priorities for " + group.Name + " and its members.");
                    cell = rowControls.GetDefaultWidget(root);
                }
                else if (column is PrioritizationGroupTableColumn priorityColumn)
                {
                    var chore = (ChoreGroup)priorityColumn.userData;
                    cell = column.GetDefaultWidget(root);
                    OptionSelector selector = cell.GetComponent<OptionSelector>();
                    selector.OnChangePriority = (_, delta) => StepGroupPriority(group, chore, delta);
                    ToolTip[] tips = selector.GetComponentsInChildren<ToolTip>(true);
                    foreach (ToolTip tip in tips)
                        tip.OnToolTip = null;
                    header.Cells.Add(new HeaderCell { Chore = chore, Selector = selector, Tips = tips });
                }
                else if (entry.Key == PortraitColumn)
                    cell = BuildGroupControls(group, header);
                else if (entry.Key == NamesColumn)
                    cell = BuildHeading(group, header);
                else
                    cell = new GameObject(entry.Key, typeof(RectTransform));
                cell.name = entry.Key;
                cell.transform.SetParent(root.transform, false);
                LayoutElement size = cell.AddOrGet<LayoutElement>();
                size.layoutPriority = 10;
                size.minWidth = size.preferredWidth = columnWidths[entry.Key];
                size.flexibleWidth = 0;
                header.Columns.Add(entry.Key, size);
                // Only the mod's own controls can outgrow a column; the row mask clips the rest.
                if (entry.Key == PortraitColumn || entry.Key == NamesColumn)
                    cell.AddOrGet<RectMask2D>();
            }
            TableRow headerRow = root.GetComponent<TableRow>();
            if (headerRow.selectMinionButton != null)
            {
                headerRow.selectMinionButton.gameObject.SetActive(false);
                headerRow.selectMinionButton.transform.SetAsLastSibling();
            }
            Graphic background = root.GetComponent<Graphic>();
            if (background == null)
                background = root.AddComponent<Image>();
            background.color = GroupRowColor;
            background.raycastTarget = true;
            PaintRowBackground(root);
            root.AddOrGet<RectMask2D>();
            root.AddComponent<PriorityGroupDropTarget>().Initialize(this, group.Id);
            header.MoveButton.SetActive(false);
            header.DropTip = root.AddOrGet<ToolTip>();
            header.Layout = root.GetComponent<HorizontalLayoutGroup>();
            header.Layout.childForceExpandWidth = false;
            header.Layout.childControlWidth = true;
            header.Layout.childAlignment = TextAnchor.MiddleLeft;
            return header;
        }

        // The native row background is a framed KImage that ConfigureContent normally styles.
        // Paint it and the row root one flat grey, so no lighter edge shows around groups.
        private static void PaintRowBackground(GameObject root)
        {
            if (rowStyle == null)
                rowStyle = Style(GroupRowColor, GroupRowColor, GroupRowColor);
            foreach (Image image in new[] { root.GetComponent<Image>(), root.GetComponentInChildren<KImage>(true) })
            {
                if (image == null)
                    continue;
                image.sprite = null;
                image.color = GroupRowColor;
                if (image is KImage styled)
                {
                    styled.colorStyleSetting = rowStyle;
                    styled.ColorState = KImage.ColorSelector.Inactive;
                }
            }
        }

        private bool SizeHeader(GroupHeader header)
        {
            bool changed = header.Layout.spacing != rowSpacing;
            header.Layout.spacing = rowSpacing;
            RectOffset padding = referenceLayout.padding;
            RectOffset current = header.Layout.padding;
            if (current.left != padding.left || current.right != padding.right ||
                current.top != padding.top || current.bottom != padding.bottom)
            {
                header.Layout.padding = new RectOffset(padding.left, padding.right, padding.top, padding.bottom);
                changed = true;
            }
            foreach (KeyValuePair<string, LayoutElement> cell in header.Columns)
            {
                float width = columnWidths[cell.Key];
                if (cell.Value.preferredWidth == width)
                    continue;
                cell.Value.minWidth = cell.Value.preferredWidth = width;
                changed = true;
            }
            return changed;
        }

        private GameObject BuildGroupControls(PriorityGroup group, GroupHeader header)
        {
            var controls = new PPanel("GroupControls")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 2
            };
            controls.AddChild(IconButton("CollapseGroup", PUITuning.Images.Arrow, "Collapse or expand this group.",
                FlatStyle, _ => ToggleCollapsed(header)).AddOnRealize(go => header.CollapseArrow = go.GetComponent<KButton>().fgImage.transform));
            return controls.Build();
        }

        private GameObject BuildHeading(PriorityGroup group, GroupHeader header)
        {
            var name = new PButton("GroupName")
            {
                Text = group.Name,
                ToolTip = "Double-click to rename this group.",
                Color = FlatStyle,
                TextStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(14),
                TextAlignment = TextAnchor.MiddleLeft,
                DynamicSize = true,
                FlexSize = new Vector2(1, 0),
                Margin = new RectOffset(4, 4, 2, 2)
            }.AddOnRealize(go =>
            {
                header.Name = go;
                ConstrainText(go);
                TMP_Text text = go.GetComponentInChildren<TMP_Text>();
                text.alignment = TextAlignmentOptions.MidlineLeft;
                go.GetComponent<KButton>().onDoubleClick += () => BeginGroupRename(group, header);
                LayoutElement labelSize = go.AddOrGet<LayoutElement>();
                labelSize.layoutPriority = 10;
                labelSize.minWidth = labelSize.preferredWidth = 0;
                labelSize.flexibleWidth = 1;
            });
            var heading = new PPanel("GroupHeading")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 2
            }.AddChild(name);
            if (group.Id != PriorityGroupState.DefaultId)
                heading.AddChild(IconButton("DeleteGroup", PUITuning.Images.Close,
                    "Confirm deletion of this group. Members move to Default and keep their current priorities.",
                    FlatStyle, _ => DeleteGroup(group)).AddOnRealize(go => header.DeleteButton = go));
            heading.AddChild(new PButton("MoveHere")
            {
                Text = "Move",
                DynamicSize = true,
                Margin = new RectOffset(6, 6, 2, 2),
                OnClick = _ => MoveHere(header)
            }.SetKleiBlueStyle().AddOnRealize(go => header.MoveButton = go));
            return heading.Build();
        }

        private void BeginGroupRename(PriorityGroup group, GroupHeader header)
        {
            if (header.NameField != null)
                return;
            var builder = new PTextField("RenameGroup")
            {
                Text = group.Name,
                PlaceholderText = "Group name",
                MaxLength = PriorityGroupState.MaxNameLength,
                MinWidth = 0,
                FlexSize = new Vector2(1, 0)
            }.SetKleiBlueStyle().AddOnRealize(field =>
            {
                TMP_InputField input = field.GetComponent<TMP_InputField>();
                input.onSubmit.AddListener(_ => SubmitGroupRename(group, header));
                input.onEndEdit.AddListener(_ =>
                {
                    if (Input.GetKeyDown(KeyCode.Escape))
                        CancelGroupRename(header);
                    else
                        SubmitGroupRename(group, header);
                });
                ToolTip tooltip = field.AddOrGet<ToolTip>();
                tooltip.SetSimpleTooltip("Press Enter to save or Escape to cancel.");
                input.onValueChanged.AddListener(_ =>
                    tooltip.SetSimpleTooltip("Press Enter to save or Escape to cancel."));
                field.AddComponent<GroupRenameEscapeHandler>().SetCancelAction(() => CancelGroupRename(header));
            });
            GameObject field = builder.Build();
            Transform parent = header.Name.transform.parent;
            int position = header.Name.transform.GetSiblingIndex();
            header.Name.SetActive(false);
            field.transform.SetParent(parent, false);
            field.transform.SetSiblingIndex(position);
            header.NameField = field;
            FocusGroupNameField(field);
        }

        private void SubmitGroupRename(PriorityGroup group, GroupHeader header)
        {
            GameObject field = header.NameField;
            if (field == null)
                return;
            string name = PTextField.GetText(field);
            PriorityGroupsData data = PriorityGroupsData.Instance;
            try
            {
                data.State.ValidateName(name, group.Id, group.WorldId);
            }
            catch (ArgumentException error)
            {
                field.GetComponent<ToolTip>().SetSimpleTooltip(error.Message);
                FocusGroupNameField(field);
                return;
            }
            data.State.Rename(group.Id, name);
            EndGroupRename(header);
            RefreshGroup(group.Id);
        }

        private static void FocusGroupNameField(GameObject field)
        {
            TMP_InputField input = field.GetComponent<TMP_InputField>();
            input.Select();
            input.ActivateInputField();
            input.selectionAnchorPosition = 0;
            input.selectionFocusPosition = input.text.Length;
        }

        private void CancelGroupRename(GroupHeader header)
        {
            if (header.NameField == null)
                return;
            EndGroupRename(header);
        }

        private static void EndGroupRename(GroupHeader header)
        {
            if (header.NameField == null)
                return;
            GameObject field = header.NameField;
            header.NameField = null;
            field.SetActive(false);
            UnityEngine.Object.Destroy(field);
            header.Name.SetActive(true);
        }

        internal static PButton IconButton(string name, Sprite sprite, string tooltip, ColorStyleSetting style,
            System.Action<GameObject> click)
        {
            return new PButton(name)
            {
                ToolTip = tooltip,
                OnClick = go => click(go),
                Sprite = sprite,
                SpriteSize = new Vector2(12, 12),
                SpriteTint = ArrowColor,
                Color = style,
                Margin = new RectOffset(4, 4, 4, 4)
            };
        }

        private void MeasureColumns()
        {
            if (columnReference == null)
            {
                columnReference = screen.rows.Find(row => row.rowType == TableRow.RowType.Header) ??
                    screen.rows.Find(row => row.rowType == TableRow.RowType.Default);
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)screen.transform);
            }
            if (columnReference == null)
                throw new InvalidOperationException("The priorities screen has no reference row.");
            if (referenceLayout == null)
            {
                referenceLayout = columnReference.GetComponent<HorizontalLayoutGroup>();
                columnReference.gameObject.AddOrGet<ColumnSizeWatcher>().Owner = this;
            }
            rowSpacing = referenceLayout.spacing;
            RectOffset padding = referenceLayout.padding;
            measuredPadding = new RectOffset(padding.left, padding.right, padding.top, padding.bottom);
            foreach (KeyValuePair<string, TableColumn> entry in columns)
            {
                if (!entry.Value.widgets_by_row.TryGetValue(columnReference, out GameObject widget))
                    throw new InvalidOperationException("The priorities screen has no widget for " + entry.Key + ".");
                widget.AddOrGet<ColumnSizeWatcher>().Owner = this;
                var rect = (RectTransform)widget.transform;
                columnWidths[entry.Key] = rect.rect.width;
            }
        }

        // Width changes are reported by ColumnSizeWatcher; spacing and padding changes do not resize anything.
        private void LateUpdate()
        {
            if (screen == null || !screen.IsScreenActive() || headers.Count == 0)
                return;
            if (!columnsChanged && !RowSettingsChanged())
                return;
            columnsChanged = false;
            UpdateColumnLayout();
        }

        private bool RowSettingsChanged()
        {
            if (referenceLayout == null || measuredPadding == null)
                return false;
            RectOffset padding = referenceLayout.padding;
            return referenceLayout.spacing != rowSpacing ||
                padding.left != measuredPadding.left || padding.right != measuredPadding.right ||
                padding.top != measuredPadding.top || padding.bottom != measuredPadding.bottom;
        }

        internal void RefreshColumnLayout()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)screen.header_content_transform);
            if (headers.Count > 0)
                UpdateColumnLayout();
        }

        private void UpdateColumnLayout()
        {
            MeasureColumns();
            foreach (GroupHeader header in headers.Values)
                if (SizeHeader(header))
                    LayoutRebuilder.MarkLayoutForRebuild((RectTransform)header.Root.transform);
        }

        internal GameObject PortraitWidget(TableRow row)
        {
            return columns[PortraitColumn].widgets_by_row.TryGetValue(row, out GameObject widget) ? widget : null;
        }

        // Builds a portrait the same way the game builds the duplicant portrait cells.
        internal GameObject CreatePortrait(GameObject parent, IAssignableIdentity identity)
        {
            GameObject portrait = columns[PortraitColumn].GetMinionWidget(parent);
            CrewPortrait crew = portrait == null ? null : portrait.GetComponent<CrewPortrait>();
            if (crew != null)
            {
                crew.SetIdentityObject(identity, false);
                crew.ForceRefresh();
            }
            return portrait;
        }

        private void EnableMemberDrag(TableRow row)
        {
            if (row.selectMinionButton != null)
                row.selectMinionButton.gameObject.AddOrGet<PriorityGroupDragSource>().Initialize(this);
            foreach (string column in new[] { NamesColumn, PortraitColumn })
                if (columns[column].widgets_by_row.TryGetValue(row, out GameObject widget))
                    widget.AddOrGet<PriorityGroupDragSource>().Initialize(this);
            row.gameObject.AddOrGet<PriorityGroupDropTarget>().InitializeMember(this, row);
        }

        internal void PlaceToolbar(bool force = true)
        {
            var close = (RectTransform)screen.CloseButton.transform;
            var parent = (RectTransform)toolbar.parent;
            Rect bounds = close.rect;
            Vector3 edge = parent.InverseTransformPoint(
                close.TransformPoint(new Vector3(bounds.xMin, bounds.center.y, 0)));
            var position = new Vector2(edge.x - ToolbarGap, edge.y);
            if (!force && position.Equals(toolbarPosition))
                return;
            toolbarPosition = position;
            // Anchoring at the parent's pivot makes anchoredPosition match parent local space.
            toolbar.anchorMin = parent.pivot;
            toolbar.anchorMax = parent.pivot;
            toolbar.pivot = new Vector2(1, 0.5f);
            toolbar.anchoredPosition = position;
        }

        private static ColorStyleSetting Style(Color normal, Color hover, Color active)
        {
            ColorStyleSetting style = ScriptableObject.CreateInstance<ColorStyleSetting>();
            style.hideFlags = HideFlags.DontUnloadUnusedAsset;
            style.inactiveColor = normal;
            style.hoverColor = hover;
            style.activeColor = active;
            style.disabledColor = normal;
            style.disabledActiveColor = normal;
            style.disabledhoverColor = normal;
            return style;
        }

        private void StepGroupPriority(PriorityGroup group, ChoreGroup chore, int delta)
        {
            PriorityGroupsData data = PriorityGroupsData.Instance;
            const int count = PriorityGroupState.MaxPriority + 1;
            int value = PriorityGroupsData.PriorityFor(group, chore);
            // Match the normal priority cells, including wraparound at either end.
            data.SetPriority(group.Id, chore, ((value + delta) % count + count) % count);
            PlayPrioritySound(delta);
            RefreshGroupPriorities(group.Id, chore);
        }

        private void ChangeGroupPriorities(PriorityGroup group, int delta)
        {
            PriorityGroupsData data = PriorityGroupsData.Instance;
            Dictionary<string, int> values = data.Preset(group);
            foreach (ChoreGroup chore in Db.Get().ChoreGroups.resources)
            {
                if (!chore.userPrioritizable)
                    continue;
                int value = Math.Max(PriorityGroupState.MinPriority,
                    Math.Min(PriorityGroupState.MaxPriority, values[chore.Id] + delta));
                if (value != values[chore.Id])
                    data.SetPriority(group.Id, chore, value);
            }
            PlayPrioritySound(delta);
            RefreshGroupPriorities(group.Id, null);
        }

        // The game's own priority cells play these; without them a click feels like it was missed.
        private static void PlayPrioritySound(int delta)
        {
            KMonoBehaviour.PlaySound(GlobalAssets.GetSound(delta > 0 ? "HUD_Click" : "HUD_Click_Deselect"));
        }

        // A priority edit never changes who is in a group, so only the changed cells are redrawn.
        private void RefreshGroupPriorities(string groupId, ChoreGroup chore)
        {
            foreach (TableColumn column in columns.Values)
            {
                if (!(column is PrioritizationGroupTableColumn priority) ||
                    (chore != null && !ReferenceEquals(priority.userData, chore)))
                    continue;
                foreach (KeyValuePair<TableRow, GameObject> widget in column.widgets_by_row)
                {
                    IAssignableIdentity identity = widget.Key == null ? null : widget.Key.GetIdentity();
                    if (identity != null && GroupIdOf(widget.Key) == groupId)
                        column.on_load_action(identity, widget.Value);
                }
            }
            RefreshPresets();
        }

        // Checks where everyone is. Only duplicants without a group are listed by location.
        internal void RefreshLocations()
        {
            PriorityGroupState state = PriorityGroupsData.Instance.State;
            bool moved = false;
            foreach (KeyValuePair<TableRow, GameObject> widget in namesColumn.widgets_by_row)
            {
                IAssignableIdentity identity = widget.Key == null ? null : widget.Key.GetIdentity();
                if (identity != null && LoadMember(widget.Key, identity, widget.Value) &&
                    state.GroupFor(MemberId(widget.Key)) == PriorityGroupState.DefaultId)
                    moved = true;
            }
            if (moved)
                Arrange(comparison, reversed);
            else
            {
                bool clustered = Clustered;
                foreach (KeyValuePair<TableRow, GroupHeader> row in rowHeaders)
                    if (members.TryGetValue(row.Key, out GroupMemberInfo info))
                        ShowAway(info, row.Value.WorldId, clustered);
                RefreshPresets();
            }
        }

        private void Update()
        {
            if (screen == null || !screen.IsScreenActive())
                return;
            if (ActiveDrag != null)
                ActiveDrag.Scroll();
            if (!ReferenceEquals(picked, null) && (picked == null || Input.GetKeyDown(KeyCode.Escape)))
                Pick(null);
            // The close button can move when the window is resized or expanded.
            PlaceToolbar(false);
            if (Time.unscaledTime < nextLocationRefresh)
                return;
            nextLocationRefresh = Time.unscaledTime + LocationRefreshSeconds;
            RefreshLocations();
        }

        private void RefreshGroup(string groupId)
        {
            Refresh(row => row.GetIdentity() != null && GroupIdOf(row) == groupId);
        }

        private void Refresh(Predicate<TableRow> affected)
        {
            var rows = new List<TableRow>();
            foreach (TableRow row in namesColumn.widgets_by_row.Keys)
                if (row != null && affected(row))
                    rows.Add(row);
            // Name-column callbacks append tooltip handlers; only refresh values that can change here.
            foreach (TableColumn column in columns.Values)
            {
                if (!(column is PrioritizationGroupTableColumn))
                    continue;
                foreach (TableRow row in rows)
                    if (column.widgets_by_row.TryGetValue(row, out GameObject widget))
                        column.on_load_action(row.GetIdentity(), widget);
            }
            foreach (TableRow row in rows)
                LoadMember(row, row.GetIdentity(), namesColumn.widgets_by_row[row]);
            Arrange(comparison, reversed);
        }

        internal bool AssignMember(MinionAssignablesProxy proxy, string groupId)
        {
            if (proxy == null || proxy.target == null)
            {
                Debug.LogWarning("Duplicant Priority Groups: the selected duplicant is no longer available.");
                return false;
            }
            PriorityGroupsData data = PriorityGroupsData.Instance;
            bool changed = data.State.GroupFor(PriorityGroupsData.MemberId(proxy.target)) != groupId;
            data.Assign(proxy.target, groupId);
            if (changed)
            {
                int memberId = PriorityGroupsData.MemberId(proxy.target);
                Refresh(row => row.GetIdentity() != null &&
                    PriorityGroupsData.MemberId(row.GetIdentity()) == memberId);
            }
            return true;
        }

        private void OnDisable()
        {
            ScreenHidden();
        }

        internal void ScreenHidden()
        {
            if (expansion != null && expansion.Expanded)
            {
                expansion.Toggle();
                SetText(expandButton, "Expand");
            }
            foreach (GroupHeader header in headers.Values)
                CancelGroupRename(header);
            Pick(null);
        }

        internal static PButton Button(string name, string text, string tooltip, System.Action<GameObject> click)
        {
            return new PButton(name)
            {
                Text = text,
                ToolTip = tooltip,
                OnClick = go => click(go),
                DynamicSize = true,
                Margin = new RectOffset(10, 10, 4, 4)
            }.SetKleiBlueStyle().AddOnRealize(ConstrainText);
        }

        internal static void ConstrainText(GameObject go)
        {
            TMP_Text label = go.GetComponentInChildren<TMP_Text>();
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            RelativeLayoutGroup layout = go.GetComponent<RelativeLayoutGroup>();
            if (layout != null)
            {
                GameObject contents = label.transform.parent == go.transform
                    ? label.gameObject : label.transform.parent.gameObject;
                layout.SetLeftEdge(contents, 0).SetRightEdge(contents, 1);
                if (contents != label.gameObject)
                    contents.GetComponent<RelativeLayoutGroup>().SetRightEdge(label.gameObject, 1);
            }
            // PLib locks button layout before realization, so changing layout rules alone is too late.
            var rect = (RectTransform)label.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(4, 2);
            rect.offsetMax = new Vector2(-4, -2);
        }

        internal static void SetText(GameObject go, string text)
        {
            go.GetComponentInChildren<TMP_Text>(true).text = text;
        }

        internal sealed class ColumnSizeWatcher : MonoBehaviour
        {
            internal PriorityGroupsScreen Owner;

            private void OnRectTransformDimensionsChange()
            {
                if (Owner != null)
                    Owner.columnsChanged = true;
            }
        }

        private sealed class GroupRenameEscapeHandler : MonoBehaviour
        {
            private System.Action cancel;

            internal void SetCancelAction(System.Action cancel)
            {
                this.cancel = cancel;
            }

            private void Update()
            {
                if (cancel != null && Input.GetKeyDown(KeyCode.Escape))
                    cancel();
            }
        }
    }
}
