using HarmonyLib;
using UnityEngine;

namespace WhichPlantDied
{
    [HarmonyPatch(typeof(StandardCropPlant), nameof(StandardCropPlant.CreateDeathNotification))]
    internal static class PlantDeathNotificationPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(StandardCropPlant __instance, Notification __result)
        {
            if (__result == null)
                return;

            Attach(__result, Grid.PosToCell(__instance), __instance.transform.position);
        }

        internal static void Attach(Notification notification, int cell, Vector3 position)
        {
            if (notification == null)
                return;

            if (!Grid.IsValidCell(cell))
            {
                Debug.LogWarning("[WhichPlantDied] Cannot locate a plant outside the game grid.");
                return;
            }

            // The plant's transform may be destroyed before the notification is clicked.
            int worldId = Grid.WorldIdx[cell];
            Notification.ClickCallback previousCallback = notification.customClickCallback;
            notification.customClickCallback = data =>
            {
                previousCallback?.Invoke(data);
                Focus(worldId, position);
            };
        }

        private static void Focus(int worldId, Vector3 position)
        {
            CameraController camera = CameraController.Instance;
            ClusterManager cluster = ClusterManager.Instance;
            if (camera == null || cluster == null || cluster.GetWorld(worldId) == null)
            {
                Debug.LogWarning("[WhichPlantDied] The plant's world or camera is no longer available.");
                return;
            }

            if (cluster.activeWorldId == worldId)
                camera.CameraGoTo(position);
            else
                camera.ActiveWorldStarWipe(worldId, position, camera.OrthographicSize);
        }
    }
}
