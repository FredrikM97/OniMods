using System.Globalization;
using DuplicantPriorityGroups;
using ModTests.Ui;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Converts the stubbed priorities screen into a preview tree. Parts the mod builds keep their real
// sizes and settings; game-owned parts use the placeholder sizes from PriorityScreenScenario.
internal static class PriorityPreview
{
    private const float RowHeight = 48;
    private const string MemberRowColor = "#ffffff";
    private const string PriorityCellColor = "#e6e6e6";
    private const string ButtonColor = "#3d4257";
    // The game tints a duplicant's cells by skill, from low to high. The exact colours are game assets.
    private const string LowSkillColor = "#ffffff";
    private const string HighSkillColor = "#bf809d";
    private const string HeaderButtonColor = "#cccccc";
    private const string HeaderIconColor = "#252a3b";

    static PriorityPreview() => PriorityIcons.Register();

    internal static UiNode DeleteConfirmation(GameObject confirmation)
    {
        string message = PriorityScreenScenario.Find(confirmation, "DeleteGroupMessage").GetComponent<TMP_Text>().text;
        var title = new UiNode("DialogTitle")
        {
            Text = PriorityGroupsScreen.DeleteConfirmationTitle,
            TextColor = "#ffffff",
            FontSize = UiTypography.TitleSize,
            FlexibleWidth = 1,
            MinHeight = 42,
            PreferredHeight = 42,
            PadLeft = 14
        };
        var titleBar = new UiNode("DialogTitleBar")
        {
            Flow = UiFlow.Row,
            Fill = "#7f3d5e",
            FlexibleWidth = 1,
            MinHeight = 42,
            PreferredHeight = 42
        }.Add(title);
        var body = new UiNode("DialogBody")
        {
            Flow = UiFlow.Column,
            Fill = "#3d4257",
            FlexibleWidth = 1,
            MinHeight = 110,
            PreferredHeight = 110,
            PadLeft = 20,
            PadRight = 20,
            PadTop = 18,
            PadBottom = 12,
            CenterContent = true
        }.Add(new UiNode("DeleteGroupMessage")
        {
            Text = message.Replace("?\n", "?\n\n", StringComparison.Ordinal),
            TextColor = "#ffffff",
            FontSize = UiTypography.BodySize,
            FlexibleWidth = 1
        });
        var buttons = new UiNode("DialogButtons")
        {
            Flow = UiFlow.Row,
            EndContent = true,
            FlexibleWidth = 1,
            MinHeight = 66,
            PreferredHeight = 66,
            Spacing = 8,
            PadRight = 16,
            PadBottom = 10
        };
        foreach (string key in new[] { "cancel", "confirm" })
        {
            GameObject button = PriorityScreenScenario.Find(confirmation, key);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            LayoutElement size = button.GetComponent<LayoutElement>();
            string fill = Hex(button.GetComponent<Image>().color);
            buttons.Add(new UiNode(key == "cancel" ? "CancelButton" : "DeleteButton")
            {
                Text = label.text,
                TextColor = label.color.a > 0 ? Hex(label.color) : "#ffffff",
                FontSize = label.fontSize > 0 ? label.fontSize : UiTypography.BodySize,
                CenterText = true,
                Fill = fill,
                Border = Darken(fill)
            }.Size(size.minWidth, size.minHeight));
        }
        var dialog = new UiNode("DeleteConfirmationDialog")
        {
            Flow = UiFlow.Column,
            Fill = "#3d4257",
            FlexibleWidth = 1,
            MinHeight = 218,
            PreferredHeight = 218
        }.Add(titleBar, body, buttons);
        return new UiNode("DeleteConfirmationPreview")
        {
            Flow = UiFlow.Free,
            Fill = "#292930"
        }.Size(870, 500).Add(dialog);
    }

    internal static UiNode Screen(PriorityScreenScenario scenario, float listHeight)
    {
        const float CloseSize = 30;
        var title = new UiNode("TitleBar")
        {
            Flow = UiFlow.Row,
            Fill = "#7f3d5e",
            FlexibleWidth = 1,
            MinHeight = 40,
            PreferredHeight = 40,
            PadLeft = 12,
            PadRight = 6
        };
        title.Add(new UiNode("Title") { Text = "MANAGE DUPLICANT PRIORITIES", TextColor = "#ffffff", FontSize = UiTypography.TitleSize },
            new UiNode("CloseButton") { Icon = "cancel", IconColor = "#ffffff", IgnoreLayout = true, AnchorX = 1 }
                .Size(CloseSize, CloseSize));
        // Like PlaceToolbar: the toolbar ignores layout and ends a small gap left of the close button,
        // so a title it covers shows up as an overlap.
        UiNode toolbar = Convert(scenario.Screen.CloseButton.transform.parent
            .Find("PriorityGroupsToolbar").gameObject, scenario);
        toolbar.AnchorX = 1;
        toolbar.OffsetX = -CloseSize - PriorityGroupsScreen.ToolbarGap;
        title.Add(toolbar);

        var list = new UiNode("List")
        {
            Flow = UiFlow.Column,
            Scrolls = true,
            Clip = scenario.Scroll.viewport.GetComponent<Mask>() is { enabled: true },
            Fill = "#ffffff",
            FlexibleWidth = 1
        };
        list.MinHeight = list.PreferredHeight = listHeight;
        list.FlexibleHeight = 1;
        foreach (Transform child in scenario.Screen.scroll_content_transform.Children)
        {
            UiNode row = Convert(child.gameObject, scenario);
            if (row != null)
                list.Add(row);
        }
        return new UiNode("PrioritiesScreen") { Flow = UiFlow.Column, Fill = "#ffffff" }
            .Add(title, ColumnTitles(scenario), list);
    }

    // Stands in for the game's header row, which the stubs do not build.
    private static UiNode ColumnTitles(PriorityScreenScenario scenario)
    {
        HorizontalLayoutGroup layout = scenario.HeaderRow.GetComponent<HorizontalLayoutGroup>();
        var row = new UiNode("ColumnTitles")
        {
            Flow = UiFlow.Row,
            Spacing = layout.spacing,
            PadLeft = layout.padding.left,
            PadRight = layout.padding.right,
            Fill = "#94979f",
            FlexibleWidth = 1
        };
        row.MinHeight = row.PreferredHeight = ((RectTransform)scenario.Screen.header_content_transform).rect.height;
        foreach (KeyValuePair<string, TableColumn> entry in scenario.Columns)
        {
            float width = entry.Value.widgets_by_row[scenario.HeaderRow].transform.rect.width;
            var cell = new UiNode(entry.Key) { MinWidth = width, PreferredWidth = width, CenterContent = true };
            if (entry.Key == "Names")
            {
                cell.Flow = UiFlow.Row;
                cell.Spacing = 6;
                cell.Add(SortToggle(), new UiNode("Label") { Text = "Everyone", TextColor = "#ffffff", FontSize = UiTypography.BodySize });
            }
            else if (entry.Value is PrioritizeRowTableColumn)
            {
                // The game's header row ends with its options (cog) button.
                cell.Flow = UiFlow.Row;
                cell.Add(Button("OptionsButton", "cog", 24));
            }
            else if (entry.Value is PrioritizationGroupTableColumn column)
            {
                // Like the game's PriorityGroupSelectorHeader: name, then the column button and sort toggle.
                cell.Flow = UiFlow.Column;
                cell.Spacing = 2;
                var label = new UiNode("Label")
                {
                    Text = ((ChoreGroup)column.userData).Name,
                    TextColor = "#ffffff",
                    // The game's header font is condensed, so long names like Researching still fit.
                    FontSize = 9,
                    Ellipsis = true,
                    CenterText = true,
                    FlexibleWidth = 1
                };
                var controls = new UiNode("Controls") { Flow = UiFlow.Row, Spacing = 2, CenterContent = true };
                controls.Add(new UiNode("PrioritizeButton")
                {
                    Fill = HeaderButtonColor,
                    Icon = "options",
                    IconColor = HeaderIconColor
                }.Size(22, 16), SortToggle());
                cell.Add(label, controls);
            }
            row.Add(cell);
        }
        return row;
    }

    private static UiNode SortToggle() =>
        new UiNode("SortToggle") { Icon = "game_speed_play", IconColor = HeaderIconColor }.Size(12, 16);

    private static UiNode Button(string name, string icon, float size) =>
        new UiNode(name) { Fill = ButtonColor, Border = Darken(ButtonColor), Icon = icon, IconColor = "#ffffff" }
            .Size(size, size);

    private static UiNode Convert(GameObject go, PriorityScreenScenario scenario, bool freeParent = false)
    {
        if (!go.activeSelf)
            return null;
        var node = new UiNode(go.name);
        RectTransform rect = go.transform;
        TableRow row = go.GetComponent<TableRow>();
        if (row != null)
        {
            node.MinHeight = node.PreferredHeight = RowHeight;
            node.Fill = MemberRowColor;
        }
        if (go.GetComponent<HorizontalLayoutGroup>() is { } horizontal)
        {
            node.Flow = UiFlow.Row;
            node.Spacing = horizontal.spacing;
            node.PadLeft = horizontal.padding.left;
            node.PadRight = horizontal.padding.right;
            node.PadTop = horizontal.padding.top;
            node.PadBottom = horizontal.padding.bottom;
        }
        if (go.GetComponent<PLibLayout>() is { } plib)
        {
            node.Flow = plib.Direction == PanelDirection.Horizontal ? UiFlow.Row : UiFlow.Column;
            node.Spacing = plib.Spacing;
            node.CenterContent = plib.Centered;
            node.FlexibleWidth = plib.FlexSize.x;
            node.FlexibleHeight = plib.FlexSize.y;
            if (plib.Margin != null)
            {
                node.PadLeft = plib.Margin.left;
                node.PadRight = plib.Margin.right;
                node.PadTop = plib.Margin.top;
                node.PadBottom = plib.Margin.bottom;
            }
            if (plib.BackColor.a > 0)
                node.Fill = Hex(plib.BackColor);
        }
        else if (go.GetComponent<RelativeLayoutGroup>() != null)
        {
            node.Flow = UiFlow.Row;
            node.CenterContent = true;
        }
        if (freeParent)
        {
            // Children of plain cells are pinned by their anchors.
            node.IgnoreLayout = true;
            node.AnchorX = rect.anchorMin.x;
            node.AnchorY = 1 - rect.anchorMin.y;
            node.Size(rect.sizeDelta.x, rect.sizeDelta.y);
        }
        if (go.GetComponent<LayoutElement>() is { } size)
        {
            node.IgnoreLayout |= size.ignoreLayout;
            SetIfPresent(ref node.MinWidth, size.minWidth);
            SetIfPresent(ref node.PreferredWidth, size.preferredWidth);
            SetIfPresent(ref node.MinHeight, size.minHeight);
            SetIfPresent(ref node.PreferredHeight, size.preferredHeight);
            if (size.flexibleWidth >= 0)
                node.FlexibleWidth = size.flexibleWidth;
            if (size.flexibleHeight >= 0)
                node.FlexibleHeight = size.flexibleHeight;
        }
        node.Clip = go.GetComponent<RectMask2D>() is { enabled: true } ||
            go.GetComponent<Mask>() is { enabled: true };
        if (go.GetComponent<Image>() is { } image)
        {
            if (image.sprite != null)
            {
                node.Icon = image.sprite.name ?? "sprite";
                node.IconColor = Hex(image.color);
                node.Rotation = -rect.localEulerAngles.z;
            }
            else if (image.color.a > 0)
            {
                node.Fill = Hex(image.color);
                // PLib buttons use the game's bordered button sprite as their background.
                if (go.GetComponent<KButton>() != null)
                    node.Border = Darken(node.Fill);
            }
        }
        if (go.GetComponent<ToolTip>() is { } tooltip)
            node.Tooltip = tooltip.Text ?? tooltip.OnToolTip?.Invoke();
        if (go.GetComponent<TMP_Text>() is { } label && !string.IsNullOrEmpty(label.text))
        {
            node.Text = label.text;
            node.FontSize = label.fontSize > 0 ? label.fontSize : UiTypography.BodySize;
            node.TextColor = label.color.a > 0 ? Hex(label.color) : "#1e1e1e";
            node.Ellipsis = label.overflowMode == TextOverflowModes.Ellipsis;
        }
        if (go.GetComponent<TMP_InputField>() is { } input)
        {
            node.Text = input.text;
            node.Fill = ButtonColor;
            node.TextColor = "#ffffff";
            node.Ellipsis = true;
            node.FlexibleWidth = 1;
            node.MinWidth = 0;
        }

        if (!GameWidget(go, node, scenario))
        {
            RelativeLayoutGroup relative = go.GetComponent<RelativeLayoutGroup>();
            bool free = node.Flow == UiFlow.Free;
            foreach (Transform child in rect.Children)
            {
                UiNode converted = Convert(child.gameObject, scenario, free);
                if (converted == null)
                    continue;
                // PLib stretches children pinned to both edges, such as constrained button labels.
                if (relative != null && relative.LeftEdges.GetValueOrDefault(child.gameObject, -1) == 0 &&
                    relative.RightEdges.GetValueOrDefault(child.gameObject, -1) == 1)
                    converted.FlexibleWidth = 1;
                node.Add(converted);
            }
        }
        bool visible = node.Fill != null || node.Text != null || node.Icon != null || node.Children.Count > 0;
        return visible || node.PreferredWidth > 0 || node.MinWidth > 0 || node.PreferredHeight > 0 ||
            node.MinHeight > 0 ? node : null;
    }

    // Draws placeholders for widgets the game owns, which the stubs only model as plain text.
    private static bool GameWidget(GameObject go, UiNode node, PriorityScreenScenario scenario)
    {
        TableRow row = go.transform.parent?.gameObject.GetComponent<TableRow>();
        if (row == null)
            return false;
        if (go.GetComponent<OptionSelector>() is { Display: { } display })
        {
            ShowPriority(node, display.fgIndex, PriorityCellColor);
            return true;
        }
        if (!scenario.Columns.TryGetValue(go.name, out TableColumn column))
            return false;
        bool native = column.widgets_by_row.TryGetValue(row, out GameObject nativeWidget) && nativeWidget == go;
        if (native)
            node.MinWidth = node.PreferredWidth = go.transform.rect.width;
        if (column is PrioritizationGroupTableColumn priorityColumn &&
            int.TryParse(node.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
        {
            string name = row.GetIdentity()?.GetProperName();
            ShowPriority(node, value, name != null && scenario.Skills.TryGetValue(
                (name, ((ChoreGroup)priorityColumn.userData).Id), out float skill)
                ? Mix(LowSkillColor, HighSkillColor, skill)
                : PriorityCellColor);
            return true;
        }
        if (go.name == "Portrait" && row.GetIdentity() != null)
        {
            node.Flow = UiFlow.Row;
            node.CenterContent = true;
            node.Add(new UiNode("CrewPortrait") { Fill = "#c9ccd4", Border = "#a3a7b2" }.Size(40, 40));
            return true;
        }
        // Default's header leaves this cell empty; other rows show the game's arrows.
        if (column is PrioritizeRowTableColumn && (native || go.transform.childCount > 0))
        {
            node.Text = null;
            node.Flow = UiFlow.Column;
            node.CenterContent = true;
            node.Add(new UiNode("Up") { Icon = "up", IconColor = "#000000" }.Size(24, 16),
                new UiNode("Down") { Icon = "down", IconColor = "#000000" }.Size(24, 16));
            return true;
        }
        if (go.name == PriorityGroupsScreen.NamesColumn && row.GetIdentity() != null)
        {
            node.Text = row.GetIdentity().GetProperName();
            node.Ellipsis = true;
            node.PadLeft = 8;
            return true;
        }
        return false;
    }

    private static void ShowPriority(UiNode node, int value, string fill)
    {
        node.Text = null;
        node.Flow = UiFlow.Free;
        node.FlexibleHeight = 1;
        node.Add(new UiNode("Priority" + value)
        {
            Icon = JobsTableScreen.priorityInfo[value].sprite.name,
            Fill = fill,
            Border = HeaderButtonColor
        }.Size(30, 30));
    }

    private static void SetIfPresent(ref float target, float value)
    {
        if (value >= 0)
            target = value;
    }

    private static string Darken(string hex)
    {
        int value = int.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int Part(int shift) => (int)(((value >> shift) & 0xff) * 0.7f);
        return "#" + Part(16).ToString("x2", CultureInfo.InvariantCulture) +
            Part(8).ToString("x2", CultureInfo.InvariantCulture) + Part(0).ToString("x2", CultureInfo.InvariantCulture);
    }

    private static string Mix(string from, string to, float amount)
    {
        int Part(string hex, int index) =>
            int.Parse(hex.AsSpan(1 + index * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        string result = "#";
        for (int i = 0; i < 3; i++)
            result += ((int)Math.Round(Part(from, i) + (Part(to, i) - Part(from, i)) * amount))
                .ToString("x2", CultureInfo.InvariantCulture);
        return result;
    }

    private static string Hex(Color color) => "#" + Channel(color.r) + Channel(color.g) + Channel(color.b);

    private static string Channel(float value) =>
        ((int)Math.Round(Math.Clamp(value, 0, 1) * 255)).ToString("x2", CultureInfo.InvariantCulture);
}
