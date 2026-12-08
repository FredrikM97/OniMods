using System;
using UnityEngine;

namespace SolarPanelAutoClearing
{
    internal static class NaturalTileDigging
    {
        internal static void QueueScan(ref SchedulerHandle pending, string name, Action<object> callback, object context)
        {
            if (!pending.IsValid)
                pending = GameScheduler.Instance.Schedule(name, 0.2f, callback, context);
        }

        internal static void CancelScan(ref SchedulerHandle pending)
        {
            if (!pending.IsValid)
                return;
            // Cancelling alone retains the callback context until the scheduled time.
            pending.entry.details.callbackData = null;
            pending.ClearScheduler();
            pending = default;
        }

        internal static void MarkForDig(int cell, PrioritySetting priority, string modName)
        {
            if (!Grid.IsValidCell(cell) || !Grid.Solid[cell] || Grid.Foundation[cell] ||
                !Grid.Element[cell].IsSolid || Grid.Element[cell].hardness == byte.MaxValue ||
                Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null)
                return;

            for (int layer = 0; layer < Grid.ObjectLayers.Length; layer++)
            {
                GameObject obj = Grid.Objects[cell, layer];
                if (obj != null && obj.GetComponent<Constructable>() != null)
                    return;
            }

            GameObject prefab = Assets.GetPrefab(new Tag("DigPlacer"));
            if (prefab == null)
                throw new InvalidOperationException("[" + modName + "] Dig placer prefab is missing.");

            // DigTool.PlaceDig depends on the player's filters, including natural backwalls.
            GameObject marker = Util.KInstantiate(prefab);
            marker.GetComponent<Diggable>().digTypeFlags = (int)Diggable.DiggableType.Tile;
            Vector3 position = Grid.CellToPosCBC(cell, Grid.SceneLayer.Move);
            position.z -= 0.15f;
            marker.transform.SetPosition(position);
            Grid.Objects[cell, (int)ObjectLayer.DigPlacer] = marker;
            marker.SetActive(true);
            marker.GetComponent<Prioritizable>().SetMasterPriority(priority);
        }
    }
}
