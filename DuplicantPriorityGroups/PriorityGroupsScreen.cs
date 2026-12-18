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
        private readonly Dictionary<string, float> columnWidths = new Dictionary<string, float>();
        private readonly Dictionary<string, List<TableRow>> groupedRows =
            new Dictionary<string, List<TableRow>>();
        private readonly HashSet<string> currentGroupIds = new HashSet<string>();
        private readonly List<PriorityGroup> orderedGroups = new List<PriorityGroup>();
        private readonly List<Transform> orderedChildren = new List<Transform>();
        private readonly List<string> obsoleteHeaders = new List<string>();
        private float rowSpacing;
        private TableRow columnReference;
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

        // The parts of a group header that change after it is built.
        private sealed class GroupHeader
        {
            internal PriorityGroup Group;
            internal GameObject Root;
            internal GameObject Gap;
            internal GameObject Name;
            internal GameObject NameField;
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
            panel.AddChild(Button("CreateGroup", "New Group", "Create a role with a shared priority preset.",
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

            MeasureColumns();
            // Default group edits also set New Duplicants priorities, so the game's row would duplicate it.
            foreach (TableRow row in screen.rows)
                if (row.rowType == TableRow.RowType.Default && row.gameObject.activeSelf)
                {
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
                string name = group.Name +
                    (group.Id == PriorityGroupState.DefaultId ? "\nNew Duplicants" : "");
                if (name != header.ShownName)
                {
                    SetText(header.Name, name);
                    header.DropTip.SetSimpleTooltip(
                        "Drag a duplicant's name or portrait here to assign them to " + group.Name + ".");
                    header.ShownName = name;
                    layoutChanged = true;
                }
                if (!header.HasCollapsedState || header.Collapsed != group.Collapsed)
                {
                    header.CollapseArrow.localEulerAngles = new Vector3(0, 0, group.Collapsed ? 0 : -90);
                    header.HasCollapsedState = true;
                    header.Collapsed = group.Collapsed;
                }
                layoutChanged |= SizeHeader(header);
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
                GameObject cell;
                if (column is PrioritizeRowTableColumn)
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
                else if (column == groupColumn && group.Id != PriorityGroupState.DefaultId)
                    cell = new PPanel("GroupActions")
                    {
                        Direction = PanelDirection.Horizontal,
                        Alignment = TextAnchor.MiddleLeft
                    }.AddChild(IconButton("DeleteGroup", PUITuning.Images.Close,
                        "Confirm deletion of this group. Members move to Default and keep their current priorities.",
                        FlatStyle, _ => DeleteGroup(group))).Build();
                else
                    cell = new GameObject(entry.Key, typeof(RectTransform));
                cell.name = entry.Key;
                cell.transform.SetParent(root.transform, false);
                LayoutElement size = cell.AddOrGet<LayoutElement>();
                size.layoutPriority = 10;
                size.minWidth = size.preferredWidth = columnWidths[entry.Key];
                size.flexibleWidth = 0;
                header.Columns.Add(entry.Key, size);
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
            root.AddOrGet<RectMask2D>();
            root.AddComponent<PriorityGroupDropTarget>().Initialize(this, group.Id);
            header.DropTip = root.AddOrGet<ToolTip>();
            header.Layout = root.GetComponent<HorizontalLayoutGroup>();
            header.Layout.childForceExpandWidth = false;
            header.Layout.childControlWidth = true;
            header.Layout.childAlignment = TextAnchor.MiddleLeft;
            return header;
        }

        private bool SizeHeader(GroupHeader header)
        {
            bool changed = header.Layout.spacing != rowSpacing;
            header.Layout.spacing = rowSpacing;
            RectOffset padding = columnReference.GetComponent<HorizontalLayoutGroup>().padding;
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
                FlatStyle, _ =>
                {
                    group.Collapsed = !group.Collapsed;
                    Arrange(comparison, reversed);
                }).AddOnRealize(go => header.CollapseArrow = go.GetComponent<KButton>().fgImage.transform));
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
            return new PPanel("GroupHeading")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft
            }.AddChild(name).Build();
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
                data.State.ValidateName(name, group.Id);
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
            rowSpacing = columnReference.GetComponent<HorizontalLayoutGroup>().spacing;
            foreach (KeyValuePair<string, TableColumn> entry in columns)
            {
                if (!entry.Value.widgets_by_row.TryGetValue(columnReference, out GameObject widget))
                    throw new InvalidOperationException("The priorities screen has no widget for " + entry.Key + ".");
                var rect = (RectTransform)widget.transform;
                columnWidths[entry.Key] = rect.rect.width;
            }
        }

        // Native layout runs after sorting and can change spacing and allocated widths.
        private void LateUpdate()
        {
            if (screen == null || !screen.IsScreenActive() || headers.Count == 0)
                return;
            UpdateColumnLayout();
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

        internal GameObject EnableMemberDrag(TableRow row)
        {
            if (row.selectMinionButton != null)
                row.selectMinionButton.gameObject.AddOrGet<PriorityGroupDragSource>().Initialize(this);
            foreach (string column in new[] { NamesColumn, PortraitColumn })
                if (columns[column].widgets_by_row.TryGetValue(row, out GameObject widget))
                    widget.AddOrGet<PriorityGroupDragSource>().Initialize(this);
            if (!columns[NamesColumn].widgets_by_row.TryGetValue(row, out GameObject name))
                throw new InvalidOperationException("The duplicant row has no name widget.");
            return name;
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
