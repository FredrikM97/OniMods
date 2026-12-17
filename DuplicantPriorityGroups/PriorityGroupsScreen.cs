using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantPriorityGroups
{
    internal sealed class PriorityGroupsScreen : MonoBehaviour
    {
        private JobsTableScreen screen;
        private Dictionary<string, TableColumn> columns;
        private GroupColumn groupColumn;
        private readonly Dictionary<string, GameObject> headers = new Dictionary<string, GameObject>();
        private Comparison<IAssignableIdentity> comparison;
        private bool reversed;
        private GameObject dialogWindow;
        private PriorityScreenExpansion expansion;
        private GameObject expandButton;
        private float nextLocationRefresh;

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
                if (column.Key == "Names")
                    columns.Add("DuplicantPriorityGroups", groupColumn);
            }
            if (!columns.ContainsKey("DuplicantPriorityGroups"))
                throw new InvalidOperationException("The priorities screen has no Names column.");

            var toolbar = new PPanel("PriorityGroupsToolbar")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 8,
                Margin = new RectOffset(4, 4, 4, 4),
                FlexSize = new Vector2(1, 0)
            };
            toolbar.AddChild(Button("CreateGroup", "New Group", "Create a role with a shared priority preset.",
                _ => ShowNameDialog(null)));
            toolbar.AddChild(Button("ExpandPriorities", "Expand", "Show a larger priorities window.", _ =>
            {
                expansion.Toggle();
                SetText(expandButton, expansion.Expanded ? "Restore Size" : "Expand");
            }).AddOnRealize(go => expandButton = go));
            GameObject host = toolbar.Build();
            host.transform.SetParent(screen.header_content_transform, false);
            host.transform.SetAsFirstSibling();
            expansion = new PriorityScreenExpansion(screen);
        }

        internal void Arrange(Comparison<IAssignableIdentity> sort, bool reverse)
        {
            comparison = sort;
            reversed = reverse;
            PriorityGroupsData data = PriorityGroupsData.Instance;
            if (data == null)
                throw new InvalidOperationException("Priority groups save data is missing.");

            foreach (GameObject divider in screen.worldDividers.Values)
                divider.SetActive(false);
            var grouped = new Dictionary<string, List<TableRow>>();
            foreach (PriorityGroup group in data.State.Groups)
                grouped.Add(group.Id, new List<TableRow>());
            foreach (TableRow row in screen.all_sortable_rows)
                grouped[data.State.GroupFor(PriorityGroupsData.MemberId(row.GetIdentity()))].Add(row);

            var obsolete = new List<string>();
            foreach (KeyValuePair<string, GameObject> header in headers)
            {
                if (!grouped.ContainsKey(header.Key))
                {
                    header.Value.SetActive(false);
                    Destroy(header.Value);
                    obsolete.Add(header.Key);
                }
            }
            foreach (string id in obsolete)
                headers.Remove(id);

            // Keep the game's New Duplicants row separate from existing group members.
            foreach (TableRow row in screen.rows)
                if (row.rowType == TableRow.RowType.Default)
                    row.transform.SetAsLastSibling();
            screen.all_sortable_rows.Clear();
            foreach (PriorityGroup group in data.State.Groups)
            {
                List<TableRow> members = grouped[group.Id];
                members.Sort((a, b) =>
                {
                    int result = sort == null
                        ? string.Compare(a.GetIdentity().GetProperName(), b.GetIdentity().GetProperName(),
                            StringComparison.CurrentCulture)
                        : sort(a.GetIdentity(), b.GetIdentity());
                    return reverse ? -Math.Sign(result) : result;
                });
                if (!headers.TryGetValue(group.Id, out GameObject header))
                {
                    header = BuildHeader(group);
                    headers.Add(group.Id, header);
                }
                SetText(header.transform.Find("CollapseGroup").gameObject,
                    (group.Collapsed ? "+ " : "- ") + group.Name + " (" + members.Count + ")");
                header.GetComponent<ToolTip>().SetSimpleTooltip(
                    "Drag a duplicant's Group button here to assign them to " + group.Name + ".");
                header.transform.SetAsLastSibling();
                foreach (TableRow row in members)
                {
                    row.gameObject.SetActive(!group.Collapsed);
                    row.transform.SetAsLastSibling();
                    screen.all_sortable_rows.Add(row);
                }
            }
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)screen.scroll_content_transform);
        }

        private GameObject BuildHeader(PriorityGroup group)
        {
            var panel = new PPanel("PriorityGroup_" + group.Id)
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 6,
                Margin = new RectOffset(4, 4, 3, 3),
                BackColor = PUITuning.Colors.SelectionBackground,
                FlexSize = new Vector2(1, 0)
            };
            panel.AddChild(Button("CollapseGroup", group.Name, "Collapse or expand this group.", _ =>
            {
                group.Collapsed = !group.Collapsed;
                Arrange(comparison, reversed);
            }));
            panel.AddChild(Button("EditPreset", "Priorities", "Edit this group's priorities and update its members.",
                _ => ShowPreset(group)));
            panel.AddChild(Button("RenameGroup", "Rename", "Rename this group.", _ => ShowNameDialog(group)));
            if (group.Id != PriorityGroupState.DefaultId)
                panel.AddChild(Button("DeleteGroup", "Delete",
                    "Move members to Default without changing their current priorities.", _ => ShowDelete(group)));
            GameObject header = panel.Build();
            header.transform.SetParent(screen.scroll_content_transform, false);
            header.AddComponent<PriorityGroupDropTarget>().Initialize(this, group.Id);
            header.AddOrGet<ToolTip>().SetSimpleTooltip(
                "Drag a duplicant's Group button here to assign them to " + group.Name + ".");
            return header;
        }

        internal void RefreshLocations()
        {
            foreach (KeyValuePair<TableRow, GameObject> widget in groupColumn.widgets_by_row)
                groupColumn.on_load_action(widget.Key.GetIdentity(), widget.Value);
        }

        private void Update()
        {
            if (screen == null || !screen.IsScreenActive() || Time.unscaledTime < nextLocationRefresh)
                return;
            nextLocationRefresh = Time.unscaledTime + 1f;
            RefreshLocations();
        }

        private void Refresh()
        {
            // Name-column callbacks append tooltip handlers; only refresh values that can change here.
            foreach (TableColumn column in columns.Values)
            {
                if (column != groupColumn && !(column is PrioritizationGroupTableColumn))
                    continue;
                foreach (KeyValuePair<TableRow, GameObject> widget in column.widgets_by_row)
                    column.on_load_action(widget.Key.GetIdentity(), widget.Value);
            }
            Arrange(comparison, reversed);
        }

        internal void ShowAssignment(IAssignableIdentity identity)
        {
            var dialog = Dialog("Assign priority group", 400, 460);
            var list = Vertical("Groups");
            MinionAssignablesProxy proxy = identity.GetSoleOwner().GetComponent<MinionAssignablesProxy>();
            PriorityGroupsData data = PriorityGroupsData.Instance;
            string selected = data.State.GroupFor(PriorityGroupsData.MemberId(identity));
            foreach (PriorityGroup group in data.State.Groups)
            {
                list.AddChild(Button("Assign_" + group.Id,
                    group.Name + (group.Id == selected ? " (current)" : ""),
                    "Apply this group's priorities to " + identity.GetProperName() + ".", _ =>
                    {
                        AssignMember(proxy, group.Id);
                    }));
            }
            dialog.Body.AddChild(Scrollable(list));
            Show(dialog);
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
                Refresh();
            return true;
        }

        private void ShowNameDialog(PriorityGroup group)
        {
            var dialog = Dialog(group == null ? "New priority group" : "Rename priority group", 420, 200);
            string name = group?.Name ?? "";
            GameObject errorLabel = null;
            dialog.Body.AddChild(new PTextField("GroupName")
            {
                Text = name,
                PlaceholderText = "Group name",
                MaxLength = 40,
                MinWidth = 320,
                OnTextChanged = (_, value) => name = value
            }.SetKleiBlueStyle());
            dialog.Body.AddChild(new PLabel("NameError") { Text = " ", DynamicSize = true }
                .AddOnRealize(go => errorLabel = go));
            dialog.Body.AddChild(Button("SaveName", "Save", "Save this group name.", _ =>
            {
                PriorityGroupsData data = PriorityGroupsData.Instance;
                try
                {
                    data.State.ValidateName(name, group?.Id);
                }
                catch (ArgumentException error)
                {
                    SetText(errorLabel, error.Message);
                    return;
                }
                if (group == null)
                    data.State.Create(name, data.Preset(data.State.Get(PriorityGroupState.DefaultId)));
                else
                    data.State.Rename(group.Id, name);
                CloseDialog();
                Refresh();
            }));
            Show(dialog);
        }

        private void ShowPreset(PriorityGroup group)
        {
            PriorityGroupsData data = PriorityGroupsData.Instance;
            var dialog = Dialog(group.Name + " priorities", 550, 550);
            dialog.Body.AddChild(new PLabel("PresetHelp")
            {
                Text = "Changes apply immediately to this chore for every member.\nOther personal priorities stay unchanged."
            });
            var list = Vertical("ChorePriorities");
            Dictionary<string, int> values = data.Preset(group);
            foreach (ChoreGroup chore in Db.Get().ChoreGroups.resources)
            {
                if (!chore.userPrioritizable)
                    continue;
                GameObject valueLabel = null;
                var row = new PPanel(chore.Id)
                {
                    Direction = PanelDirection.Horizontal,
                    Alignment = TextAnchor.MiddleLeft,
                    Spacing = 8,
                    FlexSize = new Vector2(1, 0)
                };
                row.AddChild(new PLabel("Chore") { Text = chore.Name, FlexSize = new Vector2(1, 0) });
                System.Action<int> change = delta =>
                {
                    int value = Math.Max(0, Math.Min(5, values[chore.Id] + delta));
                    if (value == values[chore.Id])
                        return;
                    values[chore.Id] = value;
                    data.SetPriority(group.Id, chore, value);
                    SetText(valueLabel, JobsTableScreen.priorityInfo[value].name);
                    Refresh();
                };
                row.AddChild(Button("Lower", "-", "Lower priority.", _ => change(-1)));
                row.AddChild(new PLabel("Value")
                {
                    Text = JobsTableScreen.priorityInfo[values[chore.Id]].name,
                    DynamicSize = true
                }
                    .AddOnRealize(go => valueLabel = go));
                row.AddChild(Button("Raise", "+", "Raise priority.", _ => change(1)));
                list.AddChild(row);
            }
            dialog.Body.AddChild(Scrollable(list));
            Show(dialog);
        }

        private void ShowDelete(PriorityGroup group)
        {
            var dialog = Dialog("Delete " + group.Name + "?", 460, 180);
            dialog.Body.AddChild(new PLabel("DeleteHelp")
            {
                Text = "Members move to Default and keep their current priorities."
            });
            dialog.Body.AddChild(Button("ConfirmDelete", "Delete", "Delete this group.", _ =>
            {
                PriorityGroupsData.Instance.State.Delete(group.Id);
                CloseDialog();
                Refresh();
            }));
            Show(dialog);
        }

        private static PPanel Vertical(string name)
        {
            return new PPanel(name)
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = new Vector2(1, 0)
            };
        }

        private static PScrollPane Scrollable(PPanel contents)
        {
            return new PScrollPane("Scroll")
            {
                Child = contents,
                ScrollVertical = true,
                FlexSize = Vector2.one,
                TrackSize = 12
            }.AddOnRealize(go =>
            {
                ScrollRect scroll = go.GetComponent<ScrollRect>();
                scroll.viewport.gameObject.AddOrGet<RectMask2D>();
            });
        }

        private static PDialog Dialog(string title, float width, float height)
        {
            var dialog = new PDialog("PriorityGroupsDialog")
            {
                Title = title,
                Parent = PDialog.GetParentObject(),
                Size = new Vector2(width, height),
                MaxSize = new Vector2(width, height),
                Draggable = true
            };
            dialog.Body.Direction = PanelDirection.Vertical;
            dialog.Body.Alignment = TextAnchor.UpperLeft;
            dialog.Body.Spacing = 8;
            dialog.AddButton("close", "Close", null, null, null);
            return dialog;
        }

        private void Show(PDialog dialog)
        {
            CloseDialog();
            dialog.AddOnRealize(go => dialogWindow = go);
            dialog.DialogClosed = _ => dialogWindow = null;
            dialog.Show();
        }

        private void CloseDialog()
        {
            if (dialogWindow != null)
                dialogWindow.GetComponent<KScreen>().Deactivate();
            dialogWindow = null;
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
                Margin = new RectOffset(7, 7, 4, 4)
            }.SetKleiBlueStyle();
        }

        internal static void SetText(GameObject go, string text)
        {
            go.GetComponentInChildren<TMP_Text>().text = text;
        }

    }
}
