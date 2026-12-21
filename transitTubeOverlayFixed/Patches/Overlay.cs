using Database;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using TransitTubeOverlay.Patches;
using UnityEngine;

namespace TransitTubeOverlay.Patches
{
    public class OverlayPatches
    {
        public static class BuildingConfig_CreateBuildingDef_Patch
        {
            /// <summary>
            /// Applies the ViewMode patch to all travel tube building configs.
            /// </summary>
            public static void PatchAll(Harmony harmony)
            {
                BuildingDef_CreateBuildingDef_PatchHelper.PatchViewMode(harmony, typeof(TravelTubeConfig));
                BuildingDef_CreateBuildingDef_PatchHelper.PatchViewMode(harmony, typeof(TravelTubeWallBridgeConfig));
                BuildingDef_CreateBuildingDef_PatchHelper.PatchViewMode(harmony, typeof(TravelTubeEntranceConfig));
            }
        }

        /*
         * Registers assets used for the overlay
         */
        [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
        public static class TransitTubeOverlayMod_AssetsInit
        {
            [HarmonyPostfix]
            public static void Postfix()
            {
                Utils.RegisterEmbeddedIcon(
                    CONSTANTS.RESSOURCESNAME.TransitTubeOverlayToggle,
                    CONSTANTS.ASSETSNAME.TransitTubeOverlayToggle
                );
                Utils.RegisterEmbeddedIcon(
                    CONSTANTS.RESSOURCESNAME.TransitTubeInput,
                    CONSTANTS.ASSETSNAME.TransitTubeInput
                );
                Utils.RegisterEmbeddedIcon(
                    CONSTANTS.RESSOURCESNAME.TransitTubeOutput,
                    CONSTANTS.ASSETSNAME.TransitTubeOutput
                );
            }
        }


        [HarmonyPatch(typeof(OverlayMenu), "InitializeToggles")]
        public class InitalizeToggles_Patch
        {
            [HarmonyPostfix]
            public static void AddTransitTubeOverlayToggleButton(List<KIconToggleMenu.ToggleInfo> ___overlayToggleInfos)
            {
                Type overlayToggleInfoType = typeof(OverlayMenu).GetNestedType("OverlayToggleInfo", BindingFlags.NonPublic);
                if (overlayToggleInfoType == null)
                {
                    Debug.LogError("[TransitTubeOverlay] Couldn't find class OverlayToggleInfo.");
                    return;
                }

                ConstructorInfo ctor = overlayToggleInfoType.GetConstructor(new Type[]
                {
                    typeof(string),          // text
                    typeof(string),          // icon_name
                    typeof(HashedString),    // sim_view
                    typeof(string),          // required_tech_item
                    typeof(Action),          // hotKey
                    typeof(string),          // tooltip
                    typeof(string)           // tooltip_header
                });

                if (ctor == null)
                {
                    Debug.LogError("[TransitTubeOverlay] OverlayToggleInfo constructor signature changed; " +
                        "the transit tube toggle was not added.");
                    return;
                }
                if (!typeof(KIconToggleMenu.ToggleInfo).IsAssignableFrom(overlayToggleInfoType))
                {
                    Debug.LogError("[TransitTubeOverlay] OverlayToggleInfo is no longer a ToggleInfo; " +
                        "the transit tube toggle was not added.");
                    return;
                }

                object newToggle = ctor.Invoke(new object[]
                {
                    Strings.Get("STRINGS.UI.OVERLAYS.TRANSITTUBE.NAME").ToString(),     // text -- unused as far as i know
                    CONSTANTS.ASSETSNAME.TransitTubeOverlayToggle,                      // icon_name
                    TransitTubeOverlay.ID,                                              // sim_view
                    "TravelTube",                                                       // required_tech_item
                    Action.NumActions,                                                  // hotKey
                    Strings.Get("STRINGS.UI.OVERLAYS.TRANSITTUBE.TOOLTIP").ToString(),  // tooltip
                    Strings.Get("STRINGS.UI.OVERLAYS.TRANSITTUBE.NAME").ToString(),     // tooltip_header
                });

                if (newToggle is KIconToggleMenu.ToggleInfo toggleInfo)
                {
                    ___overlayToggleInfos.Add(toggleInfo);
                }
                else
                {
                    Debug.LogError("[TransitTubeOverlay] Couldn't cast to toggleInfo.");
                }
            }
        }


        [HarmonyPatch(typeof(OverlayScreen), "RegisterModes")]
        public static class OverlayScreen_RegisterModes_Patch
        {
            [HarmonyPostfix]
            public static void RegisterTransitTubeOverlay(OverlayScreen __instance)
            {
                var registerModeMethod = AccessTools.Method(typeof(OverlayScreen), "RegisterMode");

                if (registerModeMethod == null)
                {
                    Debug.LogError("[TransitTubeOverlay] Failed to find RegisterMode method.");
                    return;
                }

                var overlay = new TransitTubeOverlay();

                registerModeMethod.Invoke(__instance, new object[] { overlay });
            }
        }


        /**
         * Captures real exits without relying on the game's local-variable layout.
         */
        [HarmonyPatch(typeof(TravelTube), "OnDirtyNavCellUpdated")]
        public static class TravelTube_OnDirtyNavCellUpdated_Patch
        {
            [HarmonyTranspiler]
            public static IEnumerable<CodeInstruction> CaptureRealExit(IEnumerable<CodeInstruction> instructions)
            {
                var codes = new List<CodeInstruction>(instructions);
                var matchingBranches = new List<int>();

                for (int i = 0; i < codes.Count - 2; i++)
                {
                    if (codes[i].opcode != OpCodes.Ldfld ||
                        !(codes[i].operand is FieldInfo field) ||
                        !TubeExitInstructionPattern.MatchesTubeTypeCheck(
                            field.Name,
                            codes[i + 1].opcode,
                            codes[i + 1].operand,
                            codes[i + 2].opcode,
                            (int)NavType.Tube))
                        continue;

                    matchingBranches.Add(i + 3);
                }

                if (matchingBranches.Count != 1)
                {
                    Debug.LogError(
                        $"Expected one transit tube exit check, found {matchingBranches.Count}. " +
                        "Output markers will not be updated.");
                    return codes;
                }

                var setIsValidExitOnly = AccessTools.Method(
                    typeof(TravelTubeExt), nameof(TravelTubeExt.SetIsValidExitOnly));
                int branchTargetIndex = matchingBranches[0];
                codes.InsertRange(branchTargetIndex, new[]
                {
                    new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Ldc_I4_1),
                    new CodeInstruction(OpCodes.Call, setIsValidExitOnly)
                });
                codes.InsertRange(0, new[]
                {
                    new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Ldc_I4_0),
                    new CodeInstruction(OpCodes.Call, setIsValidExitOnly)
                });
                return codes;
            }
        }

        /**
         * Vanilla stops refreshing exits once a tube is extended, so clear the stale mark then.
         */
        [HarmonyPatch(typeof(TravelTube), "UpdateExitListener")]
        public static class TravelTube_UpdateExitListener_Patch
        {
            [HarmonyPostfix]
            public static void ClearWhenNotAnExit(TravelTube __instance, bool enable)
            {
                if (!enable)
                    __instance.SetIsValidExitOnly(false);
            }
        }

        [HarmonyPatch(typeof(TravelTube), "OnCleanUp")]
        public static class TravelTube_OnCleanUp_Patch
        {
            [HarmonyPrefix]
            public static void Forget(TravelTube __instance)
            {
                __instance.SetIsValidExitOnly(false);
            }
        }

        // Scene loading can skip OnCleanUp, so drop every mark with the game.
        [HarmonyPatch(typeof(Game), "OnDestroy")]
        public static class Game_OnDestroy_Patch
        {
            [HarmonyPostfix]
            public static void ClearExitMarks()
            {
                TravelTubeExt.Clear();
            }
        }

        /**
         * Register which bit enable StatusItem display in our overlay
         */
        [HarmonyPatch(typeof(StatusItem), nameof(StatusItem.GetStatusItemOverlayBySimViewMode))]
        public static class StatusItem_GetStatusItemOverlayBySimViewMode_Patch
        {
            static bool patched = false;

            [HarmonyPrefix]
            public static void RegisterBit()
            {
                if (patched) return;
                patched = true;

                var field = typeof(StatusItem).GetField("overlayBitfieldMap", BindingFlags.NonPublic | BindingFlags.Static);
                if (field == null)
                {
                    Debug.LogError("Failed to find overlayBitfieldMap field.");
                    return;
                }

                var dict = field.GetValue(null) as Dictionary<HashedString, StatusItem.StatusItemOverlays>;
                if (dict == null)
                {
                    Debug.LogError("overlayBitfieldMap is null or invalid.");
                    return;
                }

                // Inject overlay mapping
                dict[TransitTubeOverlay.ID] = (StatusItem.StatusItemOverlays)CONSTANTS.statusItemOverlayBit;
            }
        }

        [HarmonyPatch(typeof(BuildingStatusItems), "CreateStatusItems")]
        public static class BuildingStatusItem_CreateStatusItems_Patch
        {
            [HarmonyPostfix]
            public static void EnableDisplayInTransitTubeOverlay(BuildingStatusItems __instance)
            {
                __instance.NoTubeConnected.render_overlay = TransitTubeOverlay.ID;
                __instance.NoTubeExits.render_overlay = TransitTubeOverlay.ID;
                __instance.TransitTubeEntranceWaxReady.render_overlay = TransitTubeOverlay.ID;
                __instance.NoTubeConnected.status_overlays |= CONSTANTS.statusItemOverlayBit;
                __instance.NoTubeExits.status_overlays |= CONSTANTS.statusItemOverlayBit;
                __instance.TransitTubeEntranceWaxReady.status_overlays |= CONSTANTS.statusItemOverlayBit;
                __instance.Broken.status_overlays |= CONSTANTS.statusItemOverlayBit;
                __instance.PendingDeconstruction.status_overlays |= CONSTANTS.statusItemOverlayBit;
                __instance.PendingDemolition.status_overlays |= CONSTANTS.statusItemOverlayBit;
            }
        }

        [HarmonyPatch(typeof(BuildingStatusItems), "ShowInUtilityOverlay")]
        public static class BuildingStatusItems_ShowInUtilityOverlay_Patch
        {
            [HarmonyPostfix]
            public static void AddTransitTubeOverlayCheck(
                HashedString mode,
                object data,
                BuildingStatusItems __instance,
                ref bool __result
                )
            {
                if (__result) return;
                if (mode == TransitTubeOverlay.ID)
                {
                    Tag prefabTag = ((Transform)data).GetComponent<KPrefabID>().PrefabTag;
                    __result = TransitTubeOverlay.TargetIDs.Contains(prefabTag);
                }
                return;
            }
        }
    }
}
