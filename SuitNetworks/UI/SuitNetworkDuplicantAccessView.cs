using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal sealed class SuitNetworkDuplicantAccessView
    {
        private const float AccessColumnWidth = 112;
        private const float IconColumnWidth = 54;
        private const float RowHeight = 52;

        private readonly SuitNetworkScreenModel model;
        private readonly List<GameObject> rows = new List<GameObject>();
        private readonly Dictionary<string, GameObject> rowsById = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> nameCellsById = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> accessSourceCellsById =
            new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> accessCellsById = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, string> namesById = new Dictionary<string, string>();
        private readonly List<CrewPortrait> portraits = new List<CrewPortrait>();

        private static CrewPortrait crewPortraitPrefab;
        private static ColorStyleSetting transparentButtonStyle;
        private static ColorStyleSetting searchFieldStyle;

        private GameObject listContents;
        private GameObject searchField;
        private GameObject emptyMessage;
        private SuitNetworkPortraitViewport portraitViewport;
        private ScrollRect scrollRect;
        private string networkId;
        private string filter = "";
        private bool portraitsUnavailable;

        internal SuitNetworkDuplicantAccessView(SuitNetworkScreenModel model)
        {
            this.model = model;
        }

        internal GameObject Section { get; private set; }
        internal ScrollRect ScrollRect { get { return scrollRect; } }

        internal PPanel Build()
        {
            var search = new PTextField("DuplicantSearch")
            {
                PlaceholderText = "Filter duplicants",
                FlexSize = new Vector2(1, 0),
                MinWidth = 180
            }.SetKleiBlueStyle().AddOnRealize(go =>
            {
                searchField = go;
                KImage background = go.GetComponent<KImage>();
                if (background != null)
                {
                    background.colorStyleSetting = GetSearchFieldStyle();
                    background.ApplyColorStyleSetting();
                    var outline = go.GetComponent<Outline>();
                    if (outline == null)
                        outline = go.AddComponent<Outline>();
                    outline.effectColor = new Color32(80, 94, 116, 255);
                    outline.effectDistance = new Vector2(1, -1);
                    outline.useGraphicAlpha = false;
                }
                SuitNetworkUI.SetFixedHeight(go, 34);
                TMP_InputField input = go.GetComponent<TMP_InputField>();
                if (input != null)
                {
                    input.onValueChanged.AddListener(OnFilterChanged);
                    if (input.textComponent != null)
                    {
                        input.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
                        input.textComponent.margin = new Vector4(8, 0, 8, 0);
                        input.textComponent.color = new Color32(48, 57, 70, 255);
                    }
                    TMP_Text placeholder = input.placeholder as TMP_Text;
                    if (placeholder != null)
                    {
                        placeholder.alignment = TextAlignmentOptions.MidlineLeft;
                        placeholder.margin = new Vector4(8, 0, 8, 0);
                        placeholder.color = new Color32(78, 89, 106, 255);
                    }
                }
            });
            var listBuilder = new PPanel("DuplicantList")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 3,
                Margin = new RectOffset(0, 0, 4, 4),
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go => listContents = go);
            var scroll = new PScrollPane("DuplicantsScroll")
            {
                Child = listBuilder,
                ScrollVertical = true,
                FlexSize = new Vector2(1, 3),
                TrackSize = 12
            }.AddOnRealize(SetupScrollPane);

            var accessHeading = new PLabel("DuplicantAccessHeading")
            {
                Text = "Access",
                TextAlignment = TextAnchor.MiddleCenter,
                FlexSize = Vector2.zero
            }.AddOnRealize(go => SetFixedWidth(go, AccessColumnWidth));
            var nameHeading = new PLabel("DuplicantsHeading")
            {
                Text = "Duplicants",
                Margin = new RectOffset((int)IconColumnWidth, 0, 0, 0),
                FlexSize = new Vector2(1, 0)
            };
            var header = new PPanel("DuplicantsHeader")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 8,
                FlexSize = new Vector2(1, 0)
            }.SetKleiPinkColor().AddChild(nameHeading).AddChild(accessHeading);

            return new PPanel("DuplicantAccessView")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = Vector2.one
            }.AddChild(header).AddChild(search).AddChild(scroll)
             .AddOnRealize(go => Section = go);
        }

        internal void ClearFilter()
        {
            filter = "";
            SuitNetworkUI.SetNameFieldText(searchField, "");
            ApplyFilter();
        }

        internal void Refresh(string selectedNetworkId)
        {
            networkId = selectedNetworkId;
            SuitNetworkUI.ClearRows(rows);
            rowsById.Clear();
            nameCellsById.Clear();
            accessSourceCellsById.Clear();
            accessCellsById.Clear();
            namesById.Clear();
            portraits.Clear();
            emptyMessage = null;
            portraitsUnavailable = false;

            SuitNetwork network = SuitNetworkManager.Instance.Get(networkId);
            if (network == null || listContents == null)
            {
                portraitViewport?.SetPortraits(portraits);
                return;
            }

            CrewPortrait portraitPrefab = GetCrewPortraitPrefab();
            if (portraitPrefab == null)
            {
                portraitsUnavailable = true;
                AddEmptyMessage("Duplicant portraits are unavailable.");
                portraitViewport?.SetPortraits(portraits);
                return;
            }

            int count = 0;
            var identities = new List<MinionAssignablesProxy>(Components.MinionAssignablesProxy.Items);
            foreach (MinionAssignablesProxy identity in identities)
            {
                if (identity == null)
                    continue;
                string name = identity.GetProperName() ?? "";
                string duplicantId = GetDuplicantId(identity);
                if (duplicantId == null)
                    continue;

                SuitPermission? permission = model.GetDuplicantPermission(network.Id, duplicantId);
                AddDuplicantRow(portraitPrefab, identity, name, network, duplicantId, permission);
                count++;
            }
            if (count == 0)
                AddEmptyMessage("No living duplicants available.");
            else
                ApplyFilter();
            portraitViewport?.SetPortraits(portraits);
        }

        internal void UpdateDefaultPermission(SuitNetwork network)
        {
            if (network == null)
                return;

            foreach (KeyValuePair<string, GameObject> row in rowsById)
            {
                SuitPermission? overridePermission =
                    model.GetDuplicantPermission(network.Id, row.Key);
                string text = GetAccessText(overridePermission, network.DefaultPermission);
                string source = GetAccessSourceText(overridePermission, network.DefaultPermission);
                string tooltip = GetPermissionTooltip(overridePermission, network.DefaultPermission);
                SuitNetworkUI.SetButtonText(accessCellsById[row.Key], text);
                SuitNetworkUI.SetButtonText(accessSourceCellsById[row.Key], source);
                SetTooltip(nameCellsById[row.Key], tooltip);
                SetTooltip(accessCellsById[row.Key], tooltip);
            }
        }

        private void OnFilterChanged(string text)
        {
            filter = text ?? "";
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (portraitsUnavailable)
                return;

            int matches = 0;
            foreach (KeyValuePair<string, GameObject> row in rowsById)
            {
                bool visible = string.IsNullOrWhiteSpace(filter) ||
                    namesById[row.Key].IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                row.Value.SetActive(visible);
                if (visible)
                    matches++;
            }

            if (matches == 0)
                AddEmptyMessage(string.IsNullOrWhiteSpace(filter)
                    ? "No living duplicants available."
                    : "No duplicants match this search.");
            else if (emptyMessage != null)
                emptyMessage.SetActive(false);
            portraitViewport?.MarkDirty();
        }

        private void SetupScrollPane(GameObject scrollPane)
        {
            SuitNetworkUI.AddStencilViewportMask(scrollPane);
            scrollRect = scrollPane.GetComponent<ScrollRect>();
            if (scrollRect == null)
                throw new System.InvalidOperationException("PLib scroll pane has no ScrollRect.");
            portraitViewport = scrollPane.GetComponent<SuitNetworkPortraitViewport>();
            if (portraitViewport == null)
                portraitViewport = scrollPane.AddComponent<SuitNetworkPortraitViewport>();
            portraitViewport.Initialize(scrollRect);
        }

        private void AddDuplicantRow(CrewPortrait portraitPrefab, MinionAssignablesProxy identity,
            string name, SuitNetwork network, string duplicantId, SuitPermission? permission)
        {
            GameObject nameCellObject = null;
            GameObject accessSourceObject = null;
            GameObject accessButtonObject = null;
            var nameLabel = new PLabel("DuplicantName_" + duplicantId)
            {
                Text = name,
                TextAlignment = TextAnchor.MiddleLeft,
                TextStyle = PUITuning.Fonts.TextDarkStyle,
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go =>
            {
                TMP_Text text = go.GetComponentInChildren<TMP_Text>();
                if (text == null)
                    return;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Ellipsis;
            });
            var accessSourceLabel = new PLabel("DuplicantAccessSource_" + duplicantId)
            {
                Text = GetAccessSourceText(permission, network.DefaultPermission),
                TextAlignment = TextAnchor.MiddleLeft,
                TextStyle = PUITuning.Fonts.TextDarkStyle,
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go =>
            {
                accessSourceObject = go;
                TMP_Text text = go.GetComponentInChildren<TMP_Text>();
                if (text != null)
                {
                    text.fontSize = 12;
                    text.color = new Color32(94, 94, 94, 255);
                }
            });
            var nameCell = new PPanel("DuplicantNameCell_" + duplicantId)
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 0,
                Margin = new RectOffset((int)IconColumnWidth, 0, 0, 0),
                FlexSize = new Vector2(1, 0)
            }.AddChild(nameLabel).AddChild(accessSourceLabel)
             .AddOnRealize(go => nameCellObject = go);
            var accessButton = new PButton("DuplicantAccess_" + duplicantId)
            {
                Text = GetAccessText(permission, network.DefaultPermission),
                TextAlignment = TextAnchor.MiddleCenter,
                ToolTip = GetPermissionTooltip(permission, network.DefaultPermission),
                TextStyle = PUITuning.Fonts.TextDarkStyle,
                Color = GetTransparentButtonStyle(),
                Margin = new RectOffset(0, 0, 0, 0),
                FlexSize = Vector2.zero
            }.AddOnRealize(go =>
            {
                accessButtonObject = go;
                SetFixedWidth(go, AccessColumnWidth);
            });
            accessButton.OnClick += source => CyclePermission(
                network.Id, duplicantId, nameCellObject, accessSourceObject, accessButtonObject);

            GameObject rowObject = new PPanel("Duplicant_" + duplicantId)
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 8,
                FlexSize = new Vector2(1, 0)
            }.AddChild(nameCell).AddChild(accessButton)
             .AddOnRealize(go => SuitNetworkUI.SetFixedHeight(go, RowHeight))
             .Build();
            CrewPortrait portrait = Util.KInstantiateUI<CrewPortrait>(
                portraitPrefab.gameObject, rowObject, false);
            portrait.SetIdentityObject(identity, false);
            portrait.SetAlpha(1.0f);
            LayoutElement portraitLayout = portrait.GetComponent<LayoutElement>();
            if (portraitLayout == null)
                portraitLayout = portrait.gameObject.AddComponent<LayoutElement>();
            portraitLayout.ignoreLayout = true;
            RectTransform portraitRect = Util.rectTransform(portrait.gameObject);
            portraitRect.anchorMin = new Vector2(0, 0.5f);
            portraitRect.anchorMax = new Vector2(0, 0.5f);
            portraitRect.pivot = new Vector2(0, 0.5f);
            portraitRect.anchoredPosition = new Vector2(7, 0);
            portraitRect.sizeDelta = new Vector2(32, 32);
            portraits.Add(portrait);

            Image rowBackground = SuitNetworkUI.AddDoorStyleRowBackground(
                rowObject, rows.Count % 2 != 0);
            Button rowButton = rowObject.AddComponent<Button>();
            rowButton.targetGraphic = rowBackground;
            rowButton.transition = Selectable.Transition.None;
            rowButton.onClick.AddListener(() =>
                CyclePermission(network.Id, duplicantId, nameCellObject,
                    accessSourceObject, accessButtonObject));

            rowsById[duplicantId] = rowObject;
            nameCellsById[duplicantId] = nameCellObject;
            accessSourceCellsById[duplicantId] = accessSourceObject;
            accessCellsById[duplicantId] = accessButtonObject;
            namesById[duplicantId] = name;
            SuitNetworkUI.AddRow(listContents, rows, rowObject);
        }

        private void CyclePermission(string groupId, string duplicantId,
            GameObject nameCell, GameObject accessSource, GameObject accessButton)
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(groupId);
            if (network == null)
                return;

            SuitPermission? next = model.CycleDuplicantPermission(groupId, duplicantId);
            string tooltip = GetPermissionTooltip(next, network.DefaultPermission);
            SuitNetworkUI.SetButtonText(accessSource,
                GetAccessSourceText(next, network.DefaultPermission));
            SuitNetworkUI.SetButtonText(
                accessButton, GetAccessText(next, network.DefaultPermission));
            SetTooltip(nameCell, tooltip);
            SetTooltip(accessButton, tooltip);
        }

        private void AddEmptyMessage(string message)
        {
            if (emptyMessage == null)
            {
                emptyMessage = new PLabel("EmptyDuplicantsMessage")
                {
                    FlexSize = new Vector2(1, 0),
                    TextStyle = PUITuning.Fonts.TextDarkStyle
                }.Build();
                SuitNetworkUI.AddRow(listContents, rows, emptyMessage);
            }
            SuitNetworkUI.SetButtonText(emptyMessage, message);
            emptyMessage.SetActive(true);
        }

        private static CrewPortrait GetCrewPortraitPrefab()
        {
            if (crewPortraitPrefab == null)
            {
                CrewPortrait[] portraits = Resources.FindObjectsOfTypeAll<CrewPortrait>();
                if (portraits.Length > 0)
                    crewPortraitPrefab = portraits[0];
                else
                    Debug.LogError("Suit Groups could not find ONI's duplicant portrait prefab.");
            }
            return crewPortraitPrefab;
        }

        private static string GetAccessText(SuitPermission? permission,
            SuitPermission defaultPermission)
        {
            if (!permission.HasValue || permission.Value == defaultPermission)
                return "-";
            SuitPermission effectivePermission = permission ?? defaultPermission;
            return effectivePermission.ToString().ToUpperInvariant();
        }

        private static string GetAccessSourceText(SuitPermission? permission,
            SuitPermission defaultPermission)
        {
            return !permission.HasValue || permission.Value == defaultPermission
                ? "Default Access"
                : "Custom Override";
        }

        private static string GetPermissionTooltip(SuitPermission? permission,
            SuitPermission defaultPermission)
        {
            bool usesDefault = !permission.HasValue || permission.Value == defaultPermission;
            SuitPermission effectivePermission = usesDefault ? defaultPermission : permission.Value;
            SuitPermission nextPermission = effectivePermission == SuitPermission.Allow
                ? SuitPermission.Disallow
                : SuitPermission.Allow;
            return usesDefault
                ? "Using group default: " + defaultPermission + ". Click to override with " +
                    nextPermission + "."
                : "Overridden to " + effectivePermission + ". Click to return to group default: " +
                    defaultPermission + ".";
        }

        private static string GetDuplicantId(MinionAssignablesProxy identity)
        {
            GameObject target = identity == null ? null : identity.GetTargetGameObject();
            KPrefabID prefabId = target == null ? null : target.GetComponent<KPrefabID>();
            return prefabId == null ? null : SuitNetworkRules.GetDuplicantId(prefabId.InstanceID);
        }

        private static ColorStyleSetting GetTransparentButtonStyle()
        {
            if (transparentButtonStyle == null)
            {
                transparentButtonStyle = ScriptableObject.CreateInstance<ColorStyleSetting>();
                transparentButtonStyle.activeColor = Color.clear;
                transparentButtonStyle.inactiveColor = Color.clear;
                transparentButtonStyle.hoverColor = Color.clear;
                transparentButtonStyle.disabledActiveColor = Color.clear;
                transparentButtonStyle.disabledColor = Color.clear;
                transparentButtonStyle.disabledhoverColor = Color.clear;
            }
            return transparentButtonStyle;
        }

        private static ColorStyleSetting GetSearchFieldStyle()
        {
            if (searchFieldStyle == null)
            {
                searchFieldStyle = ScriptableObject.CreateInstance<ColorStyleSetting>();
                searchFieldStyle.activeColor = new Color32(195, 205, 218, 255);
                searchFieldStyle.inactiveColor = new Color32(179, 191, 207, 255);
                searchFieldStyle.hoverColor = new Color32(207, 216, 226, 255);
                searchFieldStyle.disabledActiveColor = new Color32(171, 183, 199, 255);
                searchFieldStyle.disabledColor = new Color32(171, 183, 199, 255);
                searchFieldStyle.disabledhoverColor = new Color32(190, 201, 216, 255);
            }
            return searchFieldStyle;
        }

        private static void SetFixedWidth(GameObject element, float width)
        {
            LayoutElement sizing = GetLayoutElement(element);
            sizing.minWidth = width;
            sizing.preferredWidth = width;
            sizing.flexibleWidth = 0;
        }

        private static void SetTooltip(GameObject element, string text)
        {
            ToolTip tooltip = element == null ? null : element.GetComponent<ToolTip>();
            if (tooltip != null)
                tooltip.SetSimpleTooltip(text);
        }

        private static LayoutElement GetLayoutElement(GameObject element)
        {
            LayoutElement sizing = element.GetComponent<LayoutElement>();
            return sizing == null ? element.AddComponent<LayoutElement>() : sizing;
        }
    }
}
