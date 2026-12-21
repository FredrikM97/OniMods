using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace WhichPlantDied
{
    [HarmonyPatch(typeof(Assets), nameof(Assets.AddPrefab))]
    internal static class PlantReporterRegistration
    {
        internal static void Postfix(KPrefabID prefab)
        {
            if (prefab != null && (prefab.HasTag(GameTags.Plant) || prefab.GetComponent<ColdBreather>() != null) &&
                prefab.GetComponent<ReceptacleMonitor>() != null)
                prefab.gameObject.AddOrGet<PlantDeathReporter>();
        }
    }

    [HarmonyPatch(typeof(Notifier), nameof(Notifier.Add))]
    internal static class ExistingPlantNotificationPatch
    {
        internal static void Prefix(Notifier __instance, Notification notification, out PlantDeathReporter __state)
        {
            // Every game notification passes here; compare the title before the component lookup.
            __state = notification != null &&
                notification.Notifier == null &&
                notification.titleText == (string)STRINGS.CREATURES.STATUSITEMS.PLANTDEATH.NOTIFICATION
                ? __instance.GetComponent<PlantDeathReporter>()
                : null;
        }

        internal static void Postfix(Notifier __instance, Notification notification, PlantDeathReporter __state)
        {
            if (__state == null || notification.Notifier != __instance)
                return;

            PlantNotificationFocus.Attach(notification, Grid.PosToCell(__instance), __instance.transform.position);
            __state.MarkNotified();
        }
    }

    public sealed class PlantDeathReporter : KMonoBehaviour
    {
        private bool notified;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.Died, OnDied);
        }

        internal void MarkNotified()
        {
            notified = true;
        }

        private void OnDied(object data)
        {
            if (notified)
                return;

            ReceptacleMonitor receptacle = GetComponent<ReceptacleMonitor>();
            KPrefabID prefab = GetComponent<KPrefabID>();
            if (receptacle == null || prefab == null)
                throw new InvalidOperationException("[WhichPlantDied] A monitored plant is missing its receptacle or prefab ID.");
            if (!receptacle.Replanted || prefab.HasTag(GameTags.Uprooted))
                return;

            var notification = new Notification(STRINGS.CREATURES.STATUSITEMS.PLANTDEATH.NOTIFICATION,
                NotificationType.Bad,
                (List<Notification> notifications, object tooltipData) =>
                    string.Concat(STRINGS.CREATURES.STATUSITEMS.PLANTDEATH.NOTIFICATION_TOOLTIP,
                        notifications.ReduceMessages(countNames: false)),
                "/t\u2022 " + gameObject.GetProperName());
            gameObject.AddOrGet<Notifier>().Add(notification);
        }
    }
}
