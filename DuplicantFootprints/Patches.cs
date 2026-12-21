using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace DuplicantFootprints
{
    [HarmonyPatch(typeof(WorldContainer), "OnSpawn")]
    internal static class FootprintsWorldSpawn
    {
        private static void Postfix()
        {
            FootprintsHistory.Instance?.InvalidateWorlds();
        }
    }

    [HarmonyPatch(typeof(WorldContainer), "OnCleanUp")]
    internal static class FootprintsWorldCleanup
    {
        private static void Postfix()
        {
            FootprintsHistory.Instance?.InvalidateWorlds();
        }
    }

    [HarmonyPatch(typeof(Game), "OnDestroy")]
    internal static class FootprintsCleanup
    {
        private static void Prefix()
        {
            // Scene loading skips KMonoBehaviour.OnCleanUp.
            FootprintsHistory.Reset();
            Sampler.Reset();
            Controls.ResetPortraitPrefab();
        }
    }

    [HarmonyPatch(typeof(SaveGame), "OnPrefabInit")]
    internal static class HistoryRegistration
    {
        private static void Postfix(SaveGame __instance)
        {
            __instance.gameObject.AddOrGet<FootprintsHistory>();
        }
    }

    [HarmonyPatch(typeof(BaseMinionConfig), nameof(BaseMinionConfig.BaseMinion))]
    internal static class SamplerRegistration
    {
        private static void Postfix(GameObject __result)
        {
            __result.AddOrGet<Sampler>();
        }
    }

    [HarmonyPatch(typeof(Navigator), nameof(Navigator.AdvancePath))]
    internal static class CrossingPatch
    {
        private static void Prefix(Navigator __instance)
        {
            Sampler.ReachedPathCell(__instance);
        }
    }

    [HarmonyPatch(typeof(OverlayScreen), "RegisterModes")]
    internal static class OverlayRegistration
    {
        private static void Postfix(OverlayScreen __instance)
        {
            GameApi.RegisterOverlay(__instance, new Overlay());
        }
    }

    [HarmonyPatch(typeof(SimDebugView), "OnPrefabInit")]
    internal static class ColorRegistration
    {
        private static void Postfix(Dictionary<HashedString, Func<SimDebugView, int, Color>> ___getColourFuncs)
        {
            ___getColourFuncs[Overlay.ID] = Overlay.GetColor;
        }
    }

    [HarmonyPatch(typeof(OverlayMenu), "InitializeToggles")]
    internal static class OverlayMenuRegistration
    {
        private static void Postfix(IList ___overlayToggleInfos)
        {
            ___overlayToggleInfos.Add(GameApi.CreateToggle());
        }
    }

    [HarmonyPatch(typeof(OverlayLegend), nameof(OverlayLegend.SetLegend),
        new[] { typeof(OverlayModes.Mode), typeof(bool) })]
    internal static class ControlsRegistration
    {
        private static void Postfix(OverlayLegend __instance, OverlayModes.Mode mode, GameObject ___diagramsParent)
        {
            if (mode is Overlay travel)
            {
                travel.Controls.Show(___diagramsParent.transform.parent.gameObject);
                GameApi.RefreshLegend(__instance, travel);
            }
            else
                Overlay.Instance?.Controls.Hide();
        }
    }

    [HarmonyPatch(typeof(OverlayLegend), "OnSpawn")]
    internal static class LegendRegistration
    {
        private static void Prefix(List<OverlayLegend.OverlayInfo> ___overlayInfoList)
        {
            if (___overlayInfoList.Exists(info => info.mode == Overlay.ID))
                return;
            ___overlayInfoList.Add(new OverlayLegend.OverlayInfo
            {
                name = "STRINGS.UI.OVERLAYS.DUPLICANTFOOTPRINTS.NAME",
                mode = Overlay.ID,
                infoUnits = new List<OverlayLegend.OverlayInfoUnit>(),
                isProgrammaticallyPopulated = true
            });
        }
    }

    [HarmonyPatch(typeof(SelectToolHoverTextCard), nameof(SelectToolHoverTextCard.UpdateHoverElements))]
    internal static class HoverPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var endDrawing = AccessTools.Method(typeof(HoverTextDrawer), nameof(HoverTextDrawer.EndDrawing));
            var drawTraffic = AccessTools.Method(typeof(HoverPatch), nameof(DrawFootprints));
            int matches = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(endDrawing))
                {
                    // Append to the existing hover card before its drawing session closes.
                    yield return new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(instruction);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, drawTraffic);
                    matches++;
                }
                yield return instruction;
            }
            if (matches != 1)
                throw new InvalidOperationException("[DuplicantFootprints] Expected one hover-card EndDrawing call.");
        }

        private static void DrawFootprints(HoverTextDrawer drawer, SelectToolHoverTextCard card)
        {
            if (OverlayScreen.Instance == null || OverlayScreen.Instance.GetMode() != Overlay.ID)
                return;
            int cell = Grid.PosToCell(Camera.main.ScreenToWorldPoint(KInputManager.GetMousePos()));
            if (!Grid.IsValidCell(cell) || !Grid.IsVisible(cell) ||
                Grid.WorldIdx[cell] != ClusterManager.Instance.activeWorldId)
                return;

            drawer.BeginShadowBar();
            drawer.DrawText(ModStrings.Title, card.Styles_Title.Standard);
            drawer.NewLine();
            drawer.DrawText(Overlay.GetHoverText(cell), card.Styles_BodyText.Standard);
            drawer.EndShadowBar();
        }
    }
}
