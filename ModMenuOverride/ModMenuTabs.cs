using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KMod;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ModMenuOverride
{
    internal static class ModMenuTabs
    {
        internal sealed class TitleChange
        {
            internal Mod Mod;
            internal string Title;
        }

        internal enum Tab
        {
            Subscribed,
            Local
        }

        private static Tab selectedTab = Tab.Subscribed;
        private static GameObject tabHost;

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
                result = IsSubscribed(mod) && !IsOverriddenByLocal(mod, GetMods());
            else
                result = IsLocal(mod);
        }

        internal static void SetLocalTab(bool local)
        {
            selectedTab = local ? Tab.Local : Tab.Subscribed;
        }

        internal static bool IsOverriddenByLocal(Mod mod, IEnumerable<Mod> mods)
        {
            if (!IsSubscribed(mod) || string.IsNullOrEmpty(mod.staticID) || mods == null)
                return false;

            foreach (Mod candidate in mods)
            {
                if (IsLocal(candidate) && IsEnabled(candidate) &&
                    string.Equals(mod.staticID, candidate.staticID, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        internal static List<TitleChange> HighlightLocalOverrides()
        {
            IEnumerable<Mod> mods = GetMods();
            var changes = new List<TitleChange>();
            if (mods == null)
                return changes;

            foreach (Mod mod in mods)
            {
                if (!IsLocal(mod) || !IsOverriddenByLocalForHighlight(mod, mods))
                    continue;
                changes.Add(new TitleChange { Mod = mod, Title = mod.title });
                mod.title = mod.title + (IsEnabled(mod)
                    ? " [Local override]"
                    : " [Subscribed copy]");
            }

            return changes;
        }

        internal static void RestoreTitles(List<TitleChange> changes)
        {
            if (changes == null)
                return;
            foreach (TitleChange change in changes)
                change.Mod.title = change.Title;
        }

        private static void BuildTabs(ModsScreen screen, Transform parent)
        {
            if (tabHost != null)
                UnityEngine.Object.Destroy(tabHost);

            var panel = new PPanel("ModMenuTabs")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleCenter,
                Spacing = 0,
                BackColor = PUITuning.Colors.DialogDarkBackground,
                FlexSize = new Vector2(1, 0)
            };
            panel.AddChild(CreateTab(screen, "SubscribedModsTab", "Subscribed",
                "Show subscribed workshop mods", Tab.Subscribed));
            panel.AddChild(CreateTab(screen, "LocalModsTab", "Local / Dev",
                "Show local and development mods", Tab.Local));

            tabHost = panel.Build();
            tabHost.transform.SetParent(parent, false);
            tabHost.transform.SetSiblingIndex(0);
        }

        internal static PButton CreateTab(ModsScreen screen, string name, string text,
            string tooltip, Tab tab)
        {
            var button = new PButton(name)
            {
                Text = text,
                ToolTip = tooltip,
                DynamicSize = true,
                Margin = new RectOffset(0, 0, 0, 0),
                FlexSize = new Vector2(0.5f, 0)
            };
            button.OnClick += source => SelectTab(screen, tab);
            button.AddOnRealize(go => ConfigureTab(go, tab));
            return button;
        }

        internal static bool IsLocalTabSelected()
        {
            return selectedTab == Tab.Local;
        }

        internal static void ConfigureTab(GameObject go, Tab tab)
        {
            KButton button = go.GetComponent<KButton>();
            HideBackground(button, tab);

            LocText text = go.GetComponentInChildren<LocText>();
            if (text != null)
            {
                text.raycastTarget = false;
                text.color = tab == selectedTab
                    ? PUITuning.Colors.SelectionForeground
                    : Color.white;
            }
        }

        internal static void HideBackground(KButton button, Tab tab)
        {
            if (button == null || button.bgImage == null)
                return;
            button.bgImage.enabled = true;
            button.bgImage.raycastTarget = true;
            button.bgImage.color = tab == selectedTab
                ? PUITuning.Colors.SelectionBackground
                : Color.clear;
        }

        private static void SelectTab(ModsScreen screen, Tab tab)
        {
            selectedTab = tab;
            Transform parent = GetEntryParent(screen);
            if (parent != null)
                BuildTabs(screen, parent);

            MethodInfo rebuild = AccessTools.Method(typeof(ModsScreen), "RebuildDisplay");
            rebuild?.Invoke(screen, new object[] { screen });
        }

        private static Transform GetEntryParent(ModsScreen screen)
        {
            FieldInfo field = AccessTools.Field(typeof(ModsScreen), "entryParent");
            return field?.GetValue(screen) as Transform;
        }

        private static IEnumerable<Mod> GetMods()
        {
            Global instance = Global.Instance;
            return instance == null || instance.modManager == null
                ? null
                : instance.modManager.mods;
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
            return mod.enabled && mod.IsEnabledForActiveDlc();
        }

        private static bool IsOverriddenByLocalForHighlight(Mod mod, IEnumerable<Mod> mods)
        {
            if (!IsLocal(mod) || string.IsNullOrEmpty(mod.staticID))
                return false;

            foreach (Mod candidate in mods)
            {
                if (IsSubscribed(candidate) &&
                    string.Equals(mod.staticID, candidate.staticID, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
