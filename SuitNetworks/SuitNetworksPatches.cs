using System;
using System.Reflection;
using HarmonyLib;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    [HarmonyPatch(typeof(SuitLocker), "OnSpawn")]
    internal static class SuitLockerSpawnPatch
    {
        private static void Postfix(SuitLocker __instance)
        {
            SuitWorldData.Ensure();
            SuitDockAssignment assignment = __instance.gameObject.AddOrGet<SuitDockAssignment>();
            assignment.SetSuitType(SuitNetworkRules.GetSuitType(__instance));
        }
    }

    [HarmonyPatch(typeof(SuitLocker), "EquipTo")]
    internal static class SuitPickupPatch
    {
        private static bool Prefix(SuitLocker __instance, Equipment equipment)
        {
            SuitDockAssignment assignment = __instance.GetComponent<SuitDockAssignment>();
            string groupId = assignment == null ? null : assignment.GroupId;
            if (groupId == null)
                return true;

            SuitNetwork network = SuitNetworkManager.Instance.Get(groupId);
            if (network == null)
                return true;

            GameObject target = equipment == null ? null : equipment.GetTargetGameObject();
            KPrefabID prefabId = target == null ? null : target.GetComponent<KPrefabID>();
            string duplicantId = prefabId == null
                ? null
                : SuitNetworkRules.GetDuplicantId(prefabId.InstanceID);
            if (!network.IsAllowed(duplicantId))
                return false;

            if (target != null)
                target.AddOrGet<SuitNetworkAssociation>().SetNetwork(assignment.SuitType, groupId);
            return true;
        }
    }

    [HarmonyPatch]
    internal static class SuitMarkerAccessPatch
    {
        private static readonly Type EquipReactableType =
            AccessTools.TypeByName("SuitMarker+EquipSuitReactable");
        private static readonly FieldInfo MarkerField = AccessTools.Field(
            AccessTools.TypeByName("SuitMarker+SuitMarkerReactable"), "suitMarker");
        private static readonly FieldInfo ReactorField = AccessTools.Field(
            typeof(Reactable), "reactor");
        private static readonly MethodInfo MarkerUpdate = AccessTools.Method(
            typeof(SuitMarker), "Update");

        private static MethodBase TargetMethod()
        {
            Type reactableType = AccessTools.TypeByName("SuitMarker+SuitMarkerReactable");
            return AccessTools.Method(reactableType, "Update");
        }

        private static bool Prefix(object __instance)
        {
            if (!EquipReactableType.IsInstanceOfType(__instance))
                return true;

            GetReactableState(__instance, out SuitMarker marker, out GameObject duplicant);
            if (marker == null || duplicant == null)
                return true;

            Operational operational = marker.GetComponent<Operational>();
            if (operational != null && !operational.IsOperational)
                return true;

            if (FindAllowedSuitLocker(marker, duplicant) != null)
                return true;

            SuitWearer.Instance suitWearer = duplicant.GetSMI<SuitWearer.Instance>();
            if (suitWearer != null)
                suitWearer.UnreserveSuits();
            return false;
        }

        internal static MethodBase TargetMethodForEquip()
        {
            return AccessTools.Method(EquipReactableType, "Run");
        }

        internal static bool EquipPrefix(object __instance)
        {
            GetReactableState(__instance, out SuitMarker marker, out GameObject duplicant);
            if (marker == null || duplicant == null)
                return true;

            SuitLocker locker = FindAllowedSuitLocker(marker, duplicant);
            if (locker == null)
                return false;

            MinionIdentity identity = duplicant.GetComponent<MinionIdentity>();
            Equipment equipment = identity == null ? null : identity.GetEquipment();
            if (equipment == null)
                return false;

            locker.EquipTo(equipment);
            SuitWearer.Instance suitWearer = duplicant.GetSMI<SuitWearer.Instance>();
            if (suitWearer != null)
                suitWearer.UnreserveSuits();
            if (MarkerUpdate != null)
                MarkerUpdate.Invoke(marker, null);
            return false;
        }

        internal static bool HasAllowedSuitAt(int cell, int minionInstanceId)
        {
            GameObject markerObject = Grid.Objects[cell, 1];
            SuitMarker marker = markerObject == null
                ? null
                : markerObject.GetComponent<SuitMarker>();
            if (marker == null)
                return true;

            return HasAllowedSuitLocker(marker,
                SuitNetworkRules.GetDuplicantId(minionInstanceId));
        }

        private static void GetReactableState(object reactable, out SuitMarker marker,
            out GameObject duplicant)
        {
            marker = MarkerField.GetValue(reactable) as SuitMarker;
            duplicant = ReactorField.GetValue(reactable) as GameObject;
        }

        private static SuitLocker FindAllowedSuitLocker(SuitMarker marker, GameObject duplicant)
        {
            KPrefabID prefabId = duplicant.GetComponent<KPrefabID>();
            string duplicantId = prefabId == null
                ? null
                : SuitNetworkRules.GetDuplicantId(prefabId.InstanceID);
            return FindAllowedSuitLocker(marker, duplicantId);
        }

        private static SuitLocker FindAllowedSuitLocker(SuitMarker marker, string duplicantId)
        {
            SuitLocker selected = null;
            float selectedScore = -1f;
            ListPool<SuitLocker, SuitNetwork>.PooledList lockers =
                ListPool<SuitLocker, SuitNetwork>.Allocate();
            marker.GetAttachedLockers(lockers);
            foreach (SuitLocker locker in lockers)
            {
                if (locker == null || locker.GetPartiallyChargedOutfit() == null ||
                    !CanUseLocker(locker, duplicantId))
                    continue;

                float score = locker.GetSuitScore();
                if (score >= 1f)
                {
                    selected = locker;
                    break;
                }
                if (selected == null || score > selectedScore)
                {
                    selected = locker;
                    selectedScore = score;
                }
            }
            lockers.Recycle();
            return selected;
        }

        private static bool HasAllowedSuitLocker(SuitMarker marker, string duplicantId)
        {
            ListPool<SuitLocker, SuitNetwork>.PooledList lockers =
                ListPool<SuitLocker, SuitNetwork>.Allocate();
            marker.GetAttachedLockers(lockers);
            bool found = false;
            foreach (SuitLocker locker in lockers)
            {
                if (locker != null && locker.GetPartiallyChargedOutfit() != null &&
                    CanUseLocker(locker, duplicantId))
                {
                    found = true;
                    break;
                }
            }
            lockers.Recycle();
            return found;
        }

        private static bool CanUseLocker(SuitLocker locker, string duplicantId)
        {
            SuitDockAssignment assignment = locker.GetComponent<SuitDockAssignment>();
            SuitNetwork network = assignment == null
                ? null
                : SuitNetworkManager.Instance.Get(assignment.GroupId);
            return network == null || network.IsAllowed(duplicantId);
        }
    }

    [HarmonyPatch(typeof(Grid), "HasSuit")]
    internal static class SuitMarkerPathAccessPatch
    {
        private static bool Prefix(int cell, int minionInstanceID, ref bool __result)
        {
            if (SuitMarkerAccessPatch.HasAllowedSuitAt(cell, minionInstanceID))
                return true;

            __result = false;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class SuitMarkerEquipPatch
    {
        private static MethodBase TargetMethod()
        {
            return SuitMarkerAccessPatch.TargetMethodForEquip();
        }

        private static bool Prefix(object __instance)
        {
            return SuitMarkerAccessPatch.EquipPrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(SuitLocker.ReturnSuitWorkable), "OnCompleteWork")]
    internal static class SuitReturnPatch
    {
        private static bool Prefix(SuitLocker.ReturnSuitWorkable __instance, WorkerBase worker)
        {
            if (worker == null)
                return true;
            SuitNetworkAssociation association = worker.gameObject.GetComponent<SuitNetworkAssociation>();
            if (association == null || !association.IsWearingSuit)
                return true;

            SuitDockAssignment destination = __instance.GetComponent<SuitDockAssignment>();
            string destinationGroup = destination == null ? null : destination.GroupId;
            string destinationKey = SuitNetworkRules.NetworkKey(destination == null ? "Atmo" : destination.SuitType, destinationGroup);
            string sourceKey = SuitNetworkRules.NetworkKey(association.SuitType, association.NetworkId);
            if (SuitNetworkRules.NetworksMatch(sourceKey, destinationKey))
                return true;

            SuitLocker locker = __instance.GetComponent<SuitLocker>();
            if (locker != null)
                locker.DropSuit();
            return false;
        }
    }

    [HarmonyPatch(typeof(SuitLocker), "UnequipFrom")]
    internal static class SuitUnequipPatch
    {
        private static void Postfix(Equipment equipment)
        {
            GameObject target = equipment == null ? null : equipment.GetTargetGameObject();
            if (target != null)
            {
                SuitNetworkAssociation association = target.GetComponent<SuitNetworkAssociation>();
                if (association != null)
                    association.Clear();
            }
        }
    }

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
                "Suit Groups", icon, Action.NumActions, ToolName,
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
                assignment == null ? new SuitNetworkScreenModel() : new SuitNetworkScreenModel(assignment),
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

    [HarmonyPatch(typeof(GameInputMapping), nameof(GameInputMapping.CompareActionKeyCodes))]
    internal static class UnboundActionComparisonPatch
    {
        private static bool Prefix(Action a, Action b, ref bool __result)
        {
            if (a != Action.NumActions && b != Action.NumActions)
                return true;

            __result = false;
            return false;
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
