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
        internal const string GroupColumnId = "DuplicantPriorityGroups";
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
        private GroupColumn groupColumn;
        private readonly Dictionary<string, GroupHeader> headers = new Dictionary<string, GroupHeader>();
        private readonly Dictionary<string, Vector2> columnWidths = new Dictionary<string, Vector2>();
        private readonly Dictionary<string, List<TableRow>> groupedRows =
            new Dictionary<string, List<TableRow>>();
        private readonly HashSet<string> currentGroupIds = new HashSet<string>();
        private readonly List<PriorityGroup> orderedGroups = new List<PriorityGroup>();
        private readonly List<Transform> orderedChildren = new List<Transform>();
        private readonly List<string> obsoleteHeaders = new List<string>();
        private float rowSpacing;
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
        private static ColorStyleSetting cellStyle;

        // The parts of a group header that change after it is built.
        private sealed class GroupHeader
        {
            internal PriorityGroup Group;
            internal GameObject Root;
            internal GameObject Gap;
            internal GameObject Name;
            internal Transform CollapseArrow;
            internal ToolTip DropTip;
            internal HorizontalLayoutGroup Layout;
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

        // Matches the light grey priority cells.
        internal static ColorStyleSetting CellStyle => cellStyle ?? (cellStyle = Style(
            new Color(0.902f, 0.902f, 0.902f, 1f), new Color(0.84f, 0.84f, 0.84f, 1f),
            new Color(0.8f, 0.8f, 0.8f, 1f)));

        internal void Initialize(JobsTableScreen target, Dictionary<string, TableColumn> tableColumns)
        {
            if (screen != null)
                return;
            screen = target;
            columns = tableColumns;
            groupColumn = new GroupColumn(this) { screen = target };
            var ordered = new List<KeyValuePair<string, TableColumn>>(columns);
            columns.Clear();
            foreach (KeyValuePair<string, TableColumn> column in ordered)
            {
                columns.Add(column.Key, column.Value);
                if (column.Key == NamesColumn)
                    columns.Add(GroupColumnId, groupColumn);
            }
            if (!columns.ContainsKey(GroupColumnId))
                throw new InvalidOperationException("The priorities screen has no Names column.");
            if (screen.CloseButton == null)
                throw new InvalidOperationException("The priorities screen has no close button.");
            BuildToolbar();
            ScrollRect scroll = screen.scroll_content_transform.GetComponentInParent<ScrollRect>();
            if (scroll == null)
                throw new InvalidOperationException("The priorities screen has no scroll viewport.");
            (scroll.viewport ?? (RectTransform)scroll.transform).gameObject.AddOrGet<RectMask2D>();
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
            panel.AddChild(Button("CreateGroup", "New Group", "Create a role with a shared priority preset.",
                _ => ShowNameDialog(null)));
            panel.AddChild(Button("ExpandPriorities", "Expand", "Show a larger priorities window.", _ =>
            {
                expansion.Toggle();
                SetText(expandButton, expansion.Expanded ? "Restore Size" : "Expand");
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

            data.State.CopyDisplayOrder(orderedGroups);
            foreach (GameObject divider in screen.worldDividers.Values)
                divider.SetActive(false);
            currentGroupIds.Clear();
            foreach (PriorityGroup group in orderedGroups)
            {
                currentGroupIds.Add(group.Id);
                if (!groupedRows.TryGetValue(group.Id, out List<TableRow> members))
                {
                    members = new List<TableRow>();
                    groupedRows.Add(group.Id, members);
                }
                members.Clear();
            }
            foreach (TableRow row in screen.all_sortable_rows)
                groupedRows[data.State.GroupFor(groupColumn.MemberId(row))].Add(row);
            bool layoutChanged = RemoveObsoleteHeaders();

            // Default group edits also set New Duplicants priorities, so the game's row would duplicate it.
            foreach (TableRow row in screen.rows)
                if (row.rowType == TableRow.RowType.Default && row.gameObject.activeSelf)
                {
                    MeasureColumns(row);
                    row.gameObject.SetActive(false);
                    layoutChanged = true;
                }
            screen.all_sortable_rows.Clear();
            orderedChildren.Clear();
            foreach (PriorityGroup group in orderedGroups)
            {
                List<TableRow> members = groupedRows[group.Id];
                SortIfNeeded(members);
                if (!headers.TryGetValue(group.Id, out GroupHeader header))
                {
                    header = BuildHeader(group);
                    headers.Add(group.Id, header);
                    layoutChanged = true;
                }
                header.Group = group;
                string name = group.Name + " (" + members.Count + ")" +
                    (group.Id == PriorityGroupState.DefaultId ? "\nNew Duplicants" : "");
                if (name != header.ShownName)
                {
                    SetText(header.Name, name);
                    header.DropTip.SetSimpleTooltip(
                        "Drag a duplicant's arrow button here to assign them to " + group.Name + ".");
                    header.ShownName = name;
                    layoutChanged = true;
                }
                if (!header.HasCollapsedState || header.Collapsed != group.Collapsed)
                {
                    header.CollapseArrow.localEulerAngles = new Vector3(0, 0, group.Collapsed ? 0 : -90);
                    header.HasCollapsedState = true;
                    header.Collapsed = group.Collapsed;
                }
                if (header.Layout.spacing != rowSpacing)
                {
                    header.Layout.spacing = rowSpacing;
                    layoutChanged = true;
                }
                orderedChildren.Add(header.Gap.transform);
                orderedChildren.Add(header.Root.transform);
                foreach (TableRow row in members)
                {
                    bool visible = !group.Collapsed;
                    if (row.gameObject.activeSelf != visible)
                    {
                        row.gameObject.SetActive(visible);
                        layoutChanged = true;
                    }
                    orderedChildren.Add(row.transform);
                    screen.all_sortable_rows.Add(row);
                }
            }
            layoutChanged |= PlaceInOrder(screen.scroll_content_transform, orderedChildren);
            RefreshPresets();
            if (layoutChanged)
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)screen.scroll_content_transform);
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
                if (!currentGroupIds.Contains(header.Key))
                    obsoleteHeaders.Add(header.Key);
            foreach (string id in obsoleteHeaders)
            {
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

        private GroupHeader BuildHeader(PriorityGroup group)
        {
            var header = new GroupHeader
            {
                Group = group,
                Root = Util.KInstantiateUI(screen.prefab_row_empty, screen.scroll_content_transform.gameObject, true)
            };
            GameObject root = header.Root;
            root.name = "PriorityGroup_" + group.Id;
            header.Gap = new GameObject("PriorityGroupGap_" + group.Id, typeof(RectTransform));
            header.Gap.transform.SetParent(screen.scroll_content_transform, false);
            LayoutElement gapSize = header.Gap.AddComponent<LayoutElement>();
            gapSize.minHeight = gapSize.preferredHeight = GroupGap;
            gapSize.flexibleHeight = 0;
            foreach (KeyValuePair<string, TableColumn> entry in columns)
            {
                TableColumn column = entry.Value;
                if (column == groupColumn || entry.Key == PortraitColumn)
                    continue;
                if (column is PrioritizeRowTableColumn)
                {
                    var rowControls = new PrioritizeRowTableColumn(null,
                        (_, delta) => ChangeGroupPriorities(group, delta),
                        (_, delta) => (delta > 0 ? "Raise" : "Lower") +
                            " all chore priorities for " + group.Name + " and its members.");
                    rowControls.GetDefaultWidget(root).name = entry.Key;
                    continue;
                }
                if (column is PrioritizationGroupTableColumn priorityColumn)
                {
                    var chore = (ChoreGroup)priorityColumn.userData;
                    GameObject widget = column.GetDefaultWidget(root);
                    widget.name = chore.Id;
                    OptionSelector selector = widget.GetComponent<OptionSelector>();
                    selector.OnChangePriority = (_, delta) => StepGroupPriority(group, chore, delta);
                    ToolTip[] tips = selector.GetComponentsInChildren<ToolTip>(true);
                    foreach (ToolTip tip in tips)
                        tip.OnToolTip = null;
                    header.Cells.Add(new HeaderCell { Chore = chore, Selector = selector, Tips = tips });
                    continue;
                }

                GameObject cell = entry.Key == NamesColumn
                    ? BuildHeading(group, header)
                    : new GameObject(entry.Key, typeof(RectTransform));
                cell.transform.SetParent(root.transform, false);
                LayoutElement size = cell.AddOrGet<LayoutElement>();
                Vector2 width = HeaderWidth(entry.Key);
                size.layoutPriority = 10;
                size.minWidth = width.x;
                size.preferredWidth = width.y;
                size.flexibleWidth = 0;
                cell.AddOrGet<RectMask2D>();
            }
            TableRow headerRow = root.GetComponent<TableRow>();
            if (headerRow.selectMinionButton != null)
                headerRow.selectMinionButton.transform.SetAsLastSibling();
            Graphic background = root.GetComponent<Graphic>();
            if (background == null)
                background = root.AddComponent<Image>();
            background.color = GroupRowColor;
            background.raycastTarget = true;
            root.AddOrGet<RectMask2D>();
            root.AddComponent<PriorityGroupDropTarget>().Initialize(this, group.Id);
            header.DropTip = root.AddOrGet<ToolTip>();
            header.Layout = root.GetComponent<HorizontalLayoutGroup>();
            return header;
        }

        // The heading spans the portrait, Names, and group-button columns, since a group has no portrait
        // and the header already names the group.
        private Vector2 HeaderWidth(string column)
        {
            if (!columnWidths.TryGetValue(column, out Vector2 width))
                throw new InvalidOperationException("The priorities screen has no default widget for " + column + ".");
            if (column != NamesColumn)
                return width;
            if (!columnWidths.TryGetValue(GroupColumnId, out Vector2 group))
                throw new InvalidOperationException("The priorities screen has no group button width.");
            float min = width.x + group.x + rowSpacing, preferred = width.y + group.y + rowSpacing;
            if (columnWidths.TryGetValue(PortraitColumn, out Vector2 portrait))
            {
                min += portrait.x + rowSpacing;
                preferred += portrait.y + rowSpacing;
            }
            return new Vector2(min, preferred);
        }

        private GameObject BuildHeading(PriorityGroup group, GroupHeader header)
        {
            var heading = new PPanel("GroupHeading")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 4
            };
            heading.AddChild(IconButton("CollapseGroup", PUITuning.Images.Arrow, "Collapse or expand this group.",
                FlatStyle, _ =>
                {
                    group.Collapsed = !group.Collapsed;
                    Arrange(comparison, reversed);
                }).AddOnRealize(go => header.CollapseArrow = go.GetComponent<KButton>().fgImage.transform));
            heading.AddChild(new PButton("GroupName")
            {
                Text = group.Name,
                ToolTip = "Double-click to rename this group.",
                Color = FlatStyle,
                TextStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(16),
                TextAlignment = TextAnchor.MiddleLeft,
                FlexSize = new Vector2(1, 0),
                Margin = new RectOffset(4, 4, 2, 2)
            }.AddOnRealize(go =>
            {
                header.Name = go;
                ConstrainText(go);
                go.GetComponent<KButton>().onDoubleClick += () => ShowNameDialog(group);
                LayoutElement labelSize = go.AddOrGet<LayoutElement>();
                labelSize.layoutPriority = 10;
                labelSize.minWidth = labelSize.preferredWidth = 0;
                labelSize.flexibleWidth = 1;
            }));
            if (group.Id != PriorityGroupState.DefaultId)
                heading.AddChild(IconButton("DeleteGroup", PUITuning.Images.Close,
                    "Delete this group. Members move to Default and keep their current priorities.",
                    FlatStyle, _ => ShowDelete(group)));
            return heading.Build();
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

        private void MeasureColumns(TableRow row)
        {
            rowSpacing = row.GetComponent<HorizontalLayoutGroup>().spacing;
            foreach (KeyValuePair<string, TableColumn> entry in columns)
            {
                if (!entry.Value.widgets_by_row.TryGetValue(row, out GameObject widget))
                    continue;
                var rect = (RectTransform)widget.transform;
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                columnWidths[entry.Key] = new Vector2(LayoutUtility.GetMinWidth(rect),
                    LayoutUtility.GetPreferredWidth(rect));
            }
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
            RefreshGroup(group.Id);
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
            RefreshGroup(group.Id);
        }

        internal void RefreshLocations()
        {
            foreach (KeyValuePair<TableRow, GameObject> widget in groupColumn.widgets_by_row)
                groupColumn.on_load_action(widget.Key.GetIdentity(), widget.Value);
            RefreshPresets();
        }

        private void Update()
        {
            if (screen == null || !screen.IsScreenActive())
                return;
            if (ActiveDrag != null)
                ActiveDrag.Scroll();
            // The close button can move when the window is resized or expanded.
            PlaceToolbar(false);
            if (Time.unscaledTime < nextLocationRefresh)
                return;
            nextLocationRefresh = Time.unscaledTime + LocationRefreshSeconds;
            RefreshLocations();
        }

        // Reloads the rows of one group. Default also drives the hidden New Duplicants row.
        private void RefreshGroup(string groupId)
        {
            PriorityGroupState state = PriorityGroupsData.Instance.State;
            Refresh(row =>
            {
                IAssignableIdentity identity = row.GetIdentity();
                return identity == null
                    ? groupId == PriorityGroupState.DefaultId
                    : state.GroupFor(PriorityGroupsData.MemberId(identity)) == groupId;
            });
        }

        private void Refresh(Predicate<TableRow> affected)
        {
            var rows = new List<TableRow>();
            foreach (TableRow row in groupColumn.widgets_by_row.Keys)
                if (affected(row))
                    rows.Add(row);
            // Name-column callbacks append tooltip handlers; only refresh values that can change here.
            foreach (TableColumn column in columns.Values)
            {
                if (column != groupColumn && !(column is PrioritizationGroupTableColumn))
                    continue;
                foreach (TableRow row in rows)
                    if (column.widgets_by_row.TryGetValue(row, out GameObject widget))
                        column.on_load_action(row.GetIdentity(), widget);
            }
            Arrange(comparison, reversed);
        }

        internal bool AssignMember(MinionAssignablesProxy proxy, string groupId)
        {
            if (proxy == null || proxy.target == null)
            {
                Debug.LogWarning("Duplicant Priority Groups: the selected duplicant is no longer available.");
                CloseDialog();
                return false;
            }
            PriorityGroupsData data = PriorityGroupsData.Instance;
            bool changed = data.State.GroupFor(PriorityGroupsData.MemberId(proxy.target)) != groupId;
            data.Assign(proxy.target, groupId);
            CloseDialog();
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
            CloseDialog();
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
        }

        internal static void SetText(GameObject go, string text)
        {
            go.GetComponentInChildren<TMP_Text>().text = text;
        }
    }
}
