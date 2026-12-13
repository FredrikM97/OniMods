using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    [HarmonyPatch(typeof(DetailsScreen), "OnPrefabInit")]
    internal static class SuitNetworksScreenRegistrationPatch
    {
        private static void Postfix(DetailsScreen __instance, System.Collections.Generic.List<DetailsScreen.SideScreenRef> ___sideScreens)
        {
            SuitNetworksSideScreen.Register(__instance, ___sideScreens);
        }
    }

    [HarmonyPatch(typeof(ToolMenu), "CreateBasicTools")]
    internal static class SuitNetworksToolMenuPatch
    {
        internal const string ToolName = "SuitNetworksManagerTool";

        private static void Postfix(ToolMenu __instance)
        {
            foreach (ToolMenu.ToolCollection tool in __instance.basicTools)
            {
                foreach (ToolMenu.ToolInfo info in tool.tools)
                {
                    if (info.toolName == ToolName)
                        return;
                }
            }

            const string icon = "icon_action_disinfect";
            ToolMenu.ToolCollection collection = ToolMenu.CreateToolCollection(
                "Suit Groups", icon, Action.Invalid, ToolName,
                "Manage suit groups and duplicant access.", largeIcon: true);
            collection.tools[0].onSelectCallback = OnToolSelected;
            __instance.basicTools.Insert(Math.Min(3, __instance.basicTools.Count), collection);
        }

        private static void OnToolSelected(object data)
        {
            GameObject selectedTarget = DetailsScreen.Instance == null ? null : DetailsScreen.Instance.target;
            SuitDockAssignment assignment = selectedTarget == null
                ? null
                : selectedTarget.GetComponent<SuitDockAssignment>();
            SuitNetworkManagerDialog.Toggle(
                assignment == null ? null : assignment.GroupId,
                SuitNetworksSideScreen.NotifyNetworkManagerClosed);

            if (ToolMenu.Instance != null)
                ToolMenu.Instance.ClearSelection();
        }
    }

    [HarmonyPatch(typeof(ToolMenu), "BuildRowToggles")]
    internal static class SuitNetworksToolIconPatch
    {
        private static Sprite suitIcon;

        private static void Postfix(System.Collections.Generic.IList<ToolMenu.ToolCollection> row)
        {
            foreach (ToolMenu.ToolCollection collection in row)
            {
                if (collection.toggle == null || collection.tools.Count == 0 ||
                    collection.tools[0].toolName != SuitNetworksToolMenuPatch.ToolName)
                    continue;

                Transform iconTransform = collection.toggle.transform.Find("FG");
                Image icon = iconTransform == null ? null : iconTransform.GetComponent<Image>();
                if (icon != null)
                    icon.sprite = GetSuitIcon();
                return;
            }
        }

        private static Sprite GetSuitIcon()
        {
            if (suitIcon != null)
                return suitIcon;

            const int size = 32;
            var pixels = new Color32[size * size];
            var transparent = new Color32(0, 0, 0, 0);
            var suit = new Color32(232, 232, 232, 255);
            var detail = new Color32(74, 84, 105, 255);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = transparent;

            void Fill(int left, int bottom, int right, int top, Color32 color)
            {
                for (int y = bottom; y < top; y++)
                {
                    for (int x = left; x < right; x++)
                        pixels[y * size + x] = color;
                }
            }

            Fill(11, 23, 21, 29, suit);
            Fill(9, 20, 23, 24, suit);
            Fill(7, 17, 25, 21, suit);
            Fill(5, 11, 9, 18, suit);
            Fill(23, 11, 27, 18, suit);
            Fill(9, 9, 23, 18, suit);
            Fill(10, 7, 22, 9, detail);
            Fill(10, 3, 14, 7, suit);
            Fill(18, 3, 22, 7, suit);
            Fill(22, 12, 25, 17, detail);
            Fill(12, 21, 20, 23, detail);
            Fill(13, 14, 15, 17, detail);
            Fill(17, 14, 19, 17, detail);

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "SuitNetworksToolbarIcon",
                filterMode = FilterMode.Point
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            suitIcon = Sprite.Create(texture, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), 100f);
            suitIcon.name = "SuitNetworksToolbarIcon";
            return suitIcon;
        }
    }

    [HarmonyPatch(typeof(GameUtil), nameof(GameUtil.GetHotkeyString))]
    internal static class UnboundHotkeyPatch
    {
        private static bool Prefix(Action action, ref string __result)
        {
            if (action != Action.Invalid)
                return true;

            __result = string.Empty;
            return false;
        }
    }

    [HarmonyPatch(typeof(GameInputMapping), nameof(GameInputMapping.CompareActionKeyCodes))]
    internal static class UnboundActionComparisonPatch
    {
        private static bool Prefix(Action a, Action b, ref bool __result)
        {
            if (a == Action.Invalid || b == Action.Invalid)
            {
                __result = false;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(CameraController), "OnKeyDown")]
    internal static class SuitNetworksModalZoomPatch
    {
        private static bool Prefix(KButtonEvent e)
        {
            if (SuitNetworkManagerDialog.IsOpen &&
                (e.IsAction(Action.ZoomIn) || e.IsAction(Action.ZoomOut)))
            {
                e.Consumed = true;
                return false;
            }
            return true;
        }
    }
}
