using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KMod;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ModMenuOverride
{
    internal static class ModMenuTabs
    {
        internal sealed class CopyIndex
        {
            private sealed class Copies
            {
                internal readonly List<Mod> Local = new List<Mod>();
                internal readonly List<Mod> Subscribed = new List<Mod>();
            }

            private readonly Dictionary<string, Copies> byStaticId =
                new Dictionary<string, Copies>(StringComparer.OrdinalIgnoreCase);

            internal CopyIndex(IEnumerable<Mod> mods)
            {
                if (mods == null)
                    return;

                foreach (Mod mod in mods)
                {
                    if (string.IsNullOrEmpty(mod.staticID))
                        continue;
                    bool local = IsLocal(mod);
                    bool subscribed = !local && IsSubscribed(mod);
                    if (!local && !subscribed)
                        continue;
                    if (!byStaticId.TryGetValue(mod.staticID, out Copies copies))
                    {
                        copies = new Copies();
                        byStaticId.Add(mod.staticID, copies);
                    }
                    (local ? copies.Local : copies.Subscribed).Add(mod);
                }
            }

            internal bool TryGetOtherCopies(Mod mod, out List<Mod> copies)
            {
                copies = null;
                bool local = IsLocal(mod);
                if ((!local && !IsSubscribed(mod)) || string.IsNullOrEmpty(mod.staticID) ||
                    !byStaticId.TryGetValue(mod.staticID, out Copies matches))
                    return false;

                copies = local ? matches.Subscribed : matches.Local;
                return copies.Count > 0;
            }
        }

        internal enum Tab
        {
            Subscribed,
            Local
        }

        private static Tab selectedTab = Tab.Subscribed;
        private static GameObject tabHost;
        private static readonly Dictionary<Tab, GameObject> tabButtons =
            new Dictionary<Tab, GameObject>();
        private static CopyIndex copyIndex;
        private static List<Mod> indexedMods;
        private static readonly MethodInfo buildDisplay = AccessTools.Method(
            typeof(ModsScreen), "BuildDisplay") ??
            throw new MissingMethodException(typeof(ModsScreen).FullName, "BuildDisplay");
        private static readonly MethodInfo updateToggleAllButton = AccessTools.Method(
            typeof(ModsScreen), "UpdateToggleAllButton") ??
            throw new MissingMethodException(typeof(ModsScreen).FullName, "UpdateToggleAllButton");
        private static ColorStyleSetting selectedStyle;

        internal static void EnsureTabs(ModsScreen screen)
        {
            Transform parent = GetEntryParent(screen);
            if (parent == null)
                return;

            if (tabHost != null && tabHost.transform.parent == parent)
                return;

            BuildTabs(screen, parent);
        }

        internal static void FilterResult(Mod mod, ref bool result)
        {
            if (!result)
                return;

            if (selectedTab == Tab.Subscribed)
                result = IsSubscribed(mod);
            else
                result = IsLocal(mod);
        }

        internal static void SetLocalTab(bool local)
        {
            selectedTab = local ? Tab.Local : Tab.Subscribed;
        }

        internal static bool IsOverriddenByLocal(Mod mod, IEnumerable<Mod> mods)
        {
            if (!IsSubscribed(mod))
                return false;

            CopyIndex index = GetCopyIndex(mods);
            return IsOverriddenByLocal(mod, index);
        }

        internal static bool IsOverriddenByLocal(Mod mod, CopyIndex index)
        {
            if (!IsSubscribed(mod) || !index.TryGetOtherCopies(mod, out List<Mod> copies))
                return false;

            foreach (Mod candidate in copies)
            {
                if (IsEnabled(candidate))
                    return true;
            }

            return false;
        }

        internal static void HighlightOverrides(IEnumerable displayedMods)
        {
            List<Mod> mods = GetMods();
            if (mods == null)
                return;
            CopyIndex copiesByStaticId = RefreshCopyIndex(mods);

            foreach (object displayedMod in displayedMods)
            {
                Type entryType = displayedMod.GetType();
                int modIndex = (int)AccessTools.Field(entryType, "mod_index").GetValue(displayedMod);
                Mod mod = mods[modIndex];
                if (!copiesByStaticId.TryGetOtherCopies(mod, out List<Mod> matchingCopies))
                    continue;
                bool otherCopyEnabled = false;
                foreach (Mod candidate in matchingCopies)
                {
                    if (IsEnabled(candidate))
                    {
                        otherCopyEnabled = true;
                        break;
                    }
                }

                bool overridden = IsSubscribed(mod) && otherCopyEnabled;
                string status;
                if (overridden)
                    status = "Overridden by Local / Dev";
                else if (IsEnabled(mod))
                    status = IsLocal(mod) ? "Local / Dev selected" : "Subscribed selected";
                else
                    status = otherCopyEnabled ? "Disabled; Subscribed selected" : "Disabled";

                Transform row = (Transform)AccessTools.Field(entryType, "rect_transform")
                    .GetValue(displayedMod);
                HierarchyReferences references = row.GetComponent<HierarchyReferences>();
                if (overridden)
                    references.GetReference<LocText>("Title").fontStyle |= FontStyles.Strikethrough;
                ToolTip tooltip = references.GetReference<ToolTip>("Description");
                tooltip.AddMultiStringTooltip(status, PluginAssets.Instance.defaultTextStyleSetting);
            }
        }

        private static void BuildTabs(ModsScreen screen, Transform parent)
        {
            if (tabHost != null)
                UnityEngine.Object.Destroy(tabHost);
            tabButtons.Clear();

            var panel = new PPanel("ModMenuTabs")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleCenter,
                Spacing = 2,
                BackColor = PUITuning.Colors.SelectionBackground,
                Margin = new RectOffset(0, 0, 0, 3),
                FlexSize = new Vector2(1, 0)
            };
            panel.AddChild(CreateTab(screen, "SubscribedModsTab", "Subscribed",
                "Show subscribed mods, including copies overridden by Local / Dev", Tab.Subscribed));
            panel.AddChild(CreateTab(screen, "LocalModsTab", "Local / Dev",
                "Show local and development mods; enabled copies override subscribed mods with the same static ID",
                Tab.Local));

            tabHost = panel.Build();
            tabHost.transform.SetParent(parent, false);
            tabHost.transform.SetSiblingIndex(0);
            // Scroll content can have a canvas without a raycaster for these new graphics.
            tabHost.AddComponent<Canvas>();
            tabHost.AddComponent<GraphicRaycaster>();
        }

        internal static PButton CreateTab(ModsScreen screen, string name, string text,
            string tooltip, Tab tab)
        {
            var button = new PButton(name)
            {
                Text = text,
                ToolTip = tooltip,
                DynamicSize = true,
                Margin = new RectOffset(18, 18, 10, 10),
                FlexSize = new Vector2(0.5f, 0)
            }.SetKleiBlueStyle();
            button.OnClick += source => SelectTab(screen, tab);
            button.AddOnRealize(go =>
            {
                tabButtons[tab] = go;
                ConfigureTab(go, tab);
            });
            return button;
        }

        internal static bool IsLocalTabSelected()
        {
            return selectedTab == Tab.Local;
        }

        internal static void ConfigureTab(GameObject go, Tab tab)
        {
            KButton button = go.GetComponent<KButton>();
            ConfigureBackground(button, tab);

            LocText text = go.GetComponentInChildren<LocText>();
            if (text != null)
            {
                text.raycastTarget = false;
                text.color = tab == selectedTab
                    ? PUITuning.Colors.SelectionForeground
                    : Color.white;
            }
        }

        internal static void ConfigureBackground(KButton button, Tab tab)
        {
            if (button == null || button.bgImage == null)
                return;
            if (selectedStyle == null)
            {
                selectedStyle = ScriptableObject.CreateInstance<ColorStyleSetting>();
                selectedStyle.Init(PUITuning.Colors.SelectionBackground);
            }
            button.bgImage.enabled = true;
            button.bgImage.raycastTarget = true;
            button.bgImage.sprite = null;
            button.bgImage.type = Image.Type.Simple;
            button.bgImage.colorStyleSetting = tab == selectedTab
                ? selectedStyle
                : PUITuning.Colors.ButtonBlueStyle;
            button.bgImage.ColorState = KImage.ColorSelector.Inactive;
        }

        private static void SelectTab(ModsScreen screen, Tab tab)
        {
            if (selectedTab == tab)
                return;
            selectedTab = tab;
            foreach (KeyValuePair<Tab, GameObject> button in tabButtons)
            {
                if (button.Value != null)
                    ConfigureTab(button.Value, button.Key);
            }

            RefreshDisplay(screen);
        }

        internal static void RefreshDisplay(ModsScreen screen)
        {
            buildDisplay.Invoke(screen, null);
            updateToggleAllButton.Invoke(screen, null);
        }

        private static readonly FieldInfo entryParent = AccessTools.Field(typeof(ModsScreen), "entryParent");

        private static Transform GetEntryParent(ModsScreen screen)
        {
            return entryParent?.GetValue(screen) as Transform;
        }

        internal static List<Mod> GetMods()
        {
            Global instance = Global.Instance;
            return instance == null || instance.modManager == null
                ? null
                : instance.modManager.mods;
        }

        internal static CopyIndex RefreshCopyIndex(IEnumerable<Mod> mods)
        {
            indexedMods = mods as List<Mod>;
            copyIndex = new CopyIndex(mods);
            return copyIndex;
        }

        internal static void InvalidateCopyIndex()
        {
            copyIndex = null;
            indexedMods = null;
        }

        private static CopyIndex GetCopyIndex(IEnumerable<Mod> mods)
        {
            if (mods is List<Mod> list)
            {
                if (ReferenceEquals(list, indexedMods) && copyIndex != null)
                    return copyIndex;
                return RefreshCopyIndex(list);
            }
            return new CopyIndex(mods);
        }

        private static bool IsSubscribed(Mod mod)
        {
            return !IsLocal(mod) && (mod.is_subscribed ||
                mod.label.distribution_platform == Label.DistributionPlatform.Steam ||
                mod.label.distribution_platform == Label.DistributionPlatform.Epic ||
                mod.label.distribution_platform == Label.DistributionPlatform.Rail);
        }

        private static bool IsLocal(Mod mod)
        {
            return mod.IsLocal || mod.IsDev ||
                mod.label.distribution_platform == Label.DistributionPlatform.Local ||
                mod.label.distribution_platform == Label.DistributionPlatform.Dev;
        }

        private static bool IsEnabled(Mod mod)
        {
            return mod.IsEnabledForActiveDlc();
        }

    }
}
