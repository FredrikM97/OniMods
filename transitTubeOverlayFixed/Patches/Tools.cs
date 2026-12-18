using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

namespace TransitTubeOverlay.Patches
{
    [HarmonyPatch(typeof(FilteredDragTool))]
    public class FilteredDragTool_Patch
    {

        /**
        * Adds Transit Tube filter toggle
        */
        [HarmonyPatch("GetDefaultFilters")]
        [HarmonyPostfix]
        public static void AddTravelTubeFilterLayerToggle(
            ref ToolParameterMenu.ToggleData[] filters)
        {
            TransitTubeFilterSelection.AddFilter(ref filters);
        }



        [HarmonyPatch("OnOverlayChanged")]
        [HarmonyPrefix]
        public static bool SelectTransitTubeFilter(FilteredDragTool __instance, HashedString overlay)
        {
            if (overlay != TransitTubeOverlay.ID)
                return true;

            var activeField = AccessTools.Field(typeof(FilteredDragTool), "active");
            if (!(bool)activeField.GetValue(__instance) || GameUtil.IsCapturingTimeLapse())
                return true;

            var overlayDrivenField = AccessTools.Field(typeof(FilteredDragTool), "isOverlayDriven");
            if (!(bool)overlayDrivenField.GetValue(__instance))
            {
                AccessTools.Method(typeof(FilteredDragTool), "SaveUserFilters").Invoke(__instance, null);
            }

            AccessTools.Field(typeof(FilteredDragTool), "lastAppliedOverlay").SetValue(__instance, overlay);
            overlayDrivenField.SetValue(__instance, true);
            __instance.ResetFilter();

            var filters = (ToolParameterMenu.ToggleData[])AccessTools.Field(
                typeof(FilteredDragTool), "currentFilters").GetValue(__instance);
            TransitTubeFilterSelection.Select(filters, CONSTANTS.FILTERLAYERS.TRAVELTUBE);

            ToolMenu.Instance.toolParameterMenu.PopulateMenu(filters);
            return false;
        }


        /*
         * We are checking Ids instead of ObjectLayers because transit tubes reside in ObjectLayer.Building layer
         * Changing transit tubes' objectLayer would fuck up collision logic so we can't do that
         */
        [HarmonyPatch(nameof(FilteredDragTool.GetFilterLayerFromGameObject))]
        [HarmonyPrefix]
        public static bool AddTransiteTubeComponentIdCheck(
            GameObject input,
            ref string __result
            )
        {
            BuildingComplete buildingComplete = input.GetComponent<BuildingComplete>();
            if (buildingComplete != null)
            {
                if (!buildingComplete.prefabid.HasAnyTags(TransitTubeOverlay.TargetIDs))
                    return true;
                __result = CONSTANTS.FILTERLAYERS.TRAVELTUBE;
                return false;
            }

            BuildingUnderConstruction buildingUnderConstruction = input.GetComponent<BuildingUnderConstruction>();
            if (buildingUnderConstruction != null &&
                TransitTubeOverlay.TargetIDs.Contains(buildingUnderConstruction.Def.PrefabID)
                )
            {
                __result = CONSTANTS.FILTERLAYERS.TRAVELTUBE;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(DisconnectTool))]
    public static class DisconnectTool_Patch
    {
        /**
        * Adds Transit Tube filter toggle
        */
        [HarmonyPatch("GetDefaultFilters")]
        [HarmonyPostfix]
        public static void AddTravelTubeFilterLayerToggle(
            ref ToolParameterMenu.ToggleData[] filters)
        {
            TransitTubeFilterSelection.AddFilter(ref filters);
        }
    }
}
