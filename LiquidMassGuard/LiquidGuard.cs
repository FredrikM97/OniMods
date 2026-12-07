using System;
using System.Collections.Generic;
using UnityEngine;

namespace LiquidMassGuard
{
    public sealed class LiquidGuard : KMonoBehaviour, ISim1000ms
    {
        private const float MassLimit = 1000000f;
        private const float ChangeLimit = 1000f;
        private const double RetryDelay = 5d;

        private float[] previousMass;
        private SimHashes[] previousElement;
        private byte[] previousWorld;
        private double previousTime;
        private readonly Dictionary<int, double> pendingRemovals = new Dictionary<int, double>();

        public void Sim1000ms(float dt)
        {
            if (GameClock.Instance == null || Grid.Element == null || Grid.WorldIdx == null || Grid.CellCount <= 0)
                return;

            double now = GameClock.Instance.GetTimeAsDouble();
            if (previousMass == null || previousMass.Length != Grid.CellCount || now <= previousTime)
            {
                previousMass = new float[Grid.CellCount];
                previousElement = new SimHashes[Grid.CellCount];
                previousWorld = new byte[Grid.CellCount];
                pendingRemovals.Clear();
                Capture();
                previousTime = now;
                return;
            }

            double elapsed = now - previousTime;
            for (int cell = 0; cell < Grid.CellCount; cell++)
            {
                Element element = Grid.Element[cell];
                float mass = Grid.Mass[cell];
                SimHashes id = element == null ? SimHashes.Vacuum : element.id;
                byte world = Grid.WorldIdx[cell];
                if (id != previousElement[cell] || world != previousWorld[cell])
                    pendingRemovals.Remove(cell);
                if (element != null && element.IsLiquid && id == previousElement[cell] && world == previousWorld[cell] &&
                    mass >= MassLimit && Math.Abs((double)mass - previousMass[cell]) / elapsed >= ChangeLimit &&
                    (!pendingRemovals.TryGetValue(cell, out double requestedAt) || now - requestedAt >= RetryDelay))
                {
                    RequestRemoval(cell, id, mass);
                    pendingRemovals[cell] = now;
                }
                else if (pendingRemovals.ContainsKey(cell) && (element == null || !element.IsLiquid || mass < MassLimit))
                    pendingRemovals.Remove(cell);

                previousMass[cell] = mass;
                previousElement[cell] = id;
                previousWorld[cell] = world;
            }
            previousTime = now;
        }

        private void Capture()
        {
            for (int cell = 0; cell < Grid.CellCount; cell++)
            {
                Element element = Grid.Element[cell];
                previousMass[cell] = Grid.Mass[cell];
                previousElement[cell] = element == null ? SimHashes.Vacuum : element.id;
                previousWorld[cell] = Grid.WorldIdx[cell];
            }
        }

        private static void RequestRemoval(int cell, SimHashes element, float mass)
        {
            int world = Grid.WorldIdx[cell];
            Vector3 position = Grid.CellToPos(cell);
            SimMessages.ConsumeMass(cell, element, mass, 0);

            string message = $"Requested removal of {mass:N0} kg of {element} at cell {cell} in world {world}.";
            Debug.LogWarning("[LiquidMassGuard] " + message);
            if (NotificationManager.Instance == null)
            {
                Debug.LogError("[LiquidMassGuard] Cannot show liquid runaway notification: notification manager is unavailable.");
                return;
            }

            var notification = new Notification("Runaway liquid detected", NotificationType.BadMinor,
                (notifications, data) => message + " The cell was changing rapidly. Click to view its location.",
                expires: false, custom_click_callback: data => Focus(world, position),
                show_dismiss_button: true);
            NotificationManager.Instance.AddNotification(notification);
        }

        private static void Focus(int world, Vector3 position)
        {
            CameraController camera = CameraController.Instance;
            ClusterManager cluster = ClusterManager.Instance;
            if (camera == null || cluster == null || cluster.GetWorld(world) == null)
            {
                Debug.LogWarning("[LiquidMassGuard] The affected world or camera is no longer available.");
                return;
            }
            if (cluster.activeWorldId == world)
                camera.CameraGoTo(position);
            else
                camera.ActiveWorldStarWipe(world, position, camera.OrthographicSize);
        }
    }
}
