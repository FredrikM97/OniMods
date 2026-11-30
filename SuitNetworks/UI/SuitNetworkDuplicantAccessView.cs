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
        private sealed class DuplicantRow
        {
            internal string Id;
            internal string Name;
            internal MinionAssignablesProxy Identity;
            internal GameObject Target;
            internal GameObject Root;
            internal GameObject NameCell;
            internal GameObject AccessSource;
            internal GameObject AccessButton;
        }

        private const float AccessColumnWidth = 112;
        private const float IconColumnWidth = 54;
        private const float RowHeight = 52;

        private readonly List<GameObject> rows = new List<GameObject>();
        private readonly List<DuplicantRow> roster = new List<DuplicantRow>();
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
        private bool rosterInitialized;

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
            if (filter.Length == 0)
                return;
            filter = "";
            SuitNetworkUI.SetNameFieldText(searchField, "");
            ApplyFilter();
        }

        internal void Refresh(string selectedNetworkId)
        {
            networkId = selectedNetworkId;
            SuitNetwork network = SuitNetworkManager.Instance.Get(networkId);
            List<MinionAssignablesProxy> identities = network == null || listContents == null
                ? null
                : new List<MinionAssignablesProxy>(Components.MinionAssignablesProxy.Items);
            if (identities != null && rosterInitialized && RosterMatches(identities))
            {
                UpdateDefaultPermission(network);
                return;
            }

            SuitNetworkUI.ClearRows(rows);
            roster.Clear();
            portraits.Clear();
            emptyMessage = null;
            portraitsUnavailable = false;
            rosterInitialized = false;

            if (identities == null)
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

            foreach (MinionAssignablesProxy identity in identities)
            {
                if (identity == null)
                    continue;
                string name = identity.GetProperName() ?? "";
                string duplicantId = GetDuplicantId(identity, out GameObject target);
                if (duplicantId == null)
                    continue;

                SuitPermission? permission = network.GetOverride(duplicantId);
                roster.Add(AddDuplicantRow(portraitPrefab, identity, target, name, network,
                    duplicantId, permission));
            }
            if (roster.Count == 0)
                AddEmptyMessage("No living duplicants available.");
            else
                ApplyFilter();
            portraitViewport?.SetPortraits(portraits);
            rosterInitialized = true;
        }

        private bool RosterMatches(List<MinionAssignablesProxy> identities)
        {
            int index = 0;
            foreach (MinionAssignablesProxy identity in identities)
            {
                if (identity == null)
                    continue;
                string name = identity.GetProperName() ?? "";
                string duplicantId = GetDuplicantId(identity, out GameObject target);
                if (duplicantId == null)
                    continue;
                if (index >= roster.Count)
                    return false;
                DuplicantRow previous = roster[index];
                if (previous.Id != duplicantId || previous.Name != name ||
                    !ReferenceEquals(previous.Identity, identity) || previous.Target != target)
                    return false;
                index++;
            }
            return index == roster.Count;
        }

        internal void UpdateDefaultPermission(SuitNetwork network)
        {
            if (network == null)
                return;

            foreach (DuplicantRow row in roster)
                UpdatePermission(row, network.GetOverride(row.Id),
                    network.DefaultPermission);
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
            bool emptyFilter = string.IsNullOrWhiteSpace(filter);
            bool visibilityChanged = false;
            foreach (DuplicantRow row in roster)
            {
                bool visible = emptyFilter ||
                    row.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                if (row.Root.activeSelf != visible)
                {
                    row.Root.SetActive(visible);
                    visibilityChanged = true;
                }
                if (visible)
                    matches++;
            }

            if (matches == 0)
                AddEmptyMessage(emptyFilter
                    ? "No living duplicants available."
                    : "No duplicants match this search.");
            else if (emptyMessage != null)
                emptyMessage.SetActive(false);
            if (visibilityChanged)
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

        private DuplicantRow AddDuplicantRow(CrewPortrait portraitPrefab, MinionAssignablesProxy identity,
            GameObject target, string name, SuitNetwork network, string duplicantId, SuitPermission? permission)
        {
            var row = new DuplicantRow
            {
                Id = duplicantId,
                Name = name,
                Identity = identity,
                Target = target
            };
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
                row.AccessSource = go;
                TMP_Text text = go.GetComponentInChildren<TMP_Text>();
                if (text != null)
                {
                    text.fontSize = 12;
                    text.color = new Color32(60, 68, 80, 255);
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
             .AddOnRealize(go => row.NameCell = go);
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
                row.AccessButton = go;
                SetFixedWidth(go, AccessColumnWidth);
            });
            accessButton.OnClick += source => CyclePermission(duplicantId, row);

            GameObject rowObject = new PPanel("Duplicant_" + duplicantId)
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 8,
                FlexSize = new Vector2(1, 0)
            }.AddChild(nameCell).AddChild(accessButton)
             .AddOnRealize(go => SuitNetworkUI.SetFixedHeight(go, RowHeight))
             .Build();
            row.Root = rowObject;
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
            rowButton.onClick.AddListener(() => CyclePermission(duplicantId, row));

            SuitNetworkUI.AddRow(listContents, rows, rowObject);
            return row;
        }

        private void CyclePermission(string duplicantId, DuplicantRow row)
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(networkId);
            if (network == null)
                return;

            SuitPermission? next = SuitNetworkManager.Instance.CycleOverride(networkId, duplicantId);
            UpdatePermission(row, next, network.DefaultPermission);
        }

        private static void UpdatePermission(DuplicantRow row, SuitPermission? permission,
            SuitPermission defaultPermission)
        {
            string tooltip = GetPermissionTooltip(permission, defaultPermission);
            SuitNetworkUI.SetButtonText(row.AccessSource, GetAccessSourceText(permission, defaultPermission));
            SuitNetworkUI.SetButtonText(row.AccessButton, GetAccessText(permission, defaultPermission));
            SetTooltip(row.NameCell, tooltip);
            SetTooltip(row.AccessButton, tooltip);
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
            return permission.Value.ToString().ToUpperInvariant();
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

        private static string GetDuplicantId(MinionAssignablesProxy identity, out GameObject target)
        {
            target = identity == null ? null : identity.GetTargetGameObject();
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
