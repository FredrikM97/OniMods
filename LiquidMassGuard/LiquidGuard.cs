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
        // Check one slice per second to spread a full scan across five simulated seconds.
        private const int Slices = 5;

        private float[] previousMass;
        private ushort[] previousElement;
        private byte[] previousWorld;
        private readonly double[] sliceTime = new double[Slices];
        private double lastScanTime;
        private int nextSlice;
        private float nextPausedCheck;
        private readonly Dictionary<int, double> pendingRemovals = new Dictionary<int, double>();
        private readonly HashSet<int> requestedCells = new HashSet<int>();

        public void Sim1000ms(float dt)
        {
            Scan(nextSlice);
            nextSlice = (nextSlice + 1) % Slices;
        }

        private void Update()
        {
            SpeedControlScreen speed = SpeedControlScreen.Instance;
            if (speed == null || !speed.IsPaused || Time.unscaledTime < nextPausedCheck)
                return;
            nextPausedCheck = Time.unscaledTime + 1f;
            if (GameClock.Instance != null && (previousMass == null || previousMass.Length != Grid.CellCount ||
                GameClock.Instance.GetTimeAsDouble() != lastScanTime))
                for (int slice = 0; slice < Slices; slice++)
                    Scan(slice);
        }

        private void Scan(int slice)
        {
            if (GameClock.Instance == null || Grid.Element == null || Grid.WorldIdx == null || Grid.CellCount <= 0 ||
                ElementLoader.elements == null)
                return;

            double now = GameClock.Instance.GetTimeAsDouble();
            lastScanTime = now;
            if (previousMass == null || previousMass.Length != Grid.CellCount || now < sliceTime[slice])
            {
                Capture(now);
                return;
            }
            double elapsed = now - sliceTime[slice];
            if (elapsed <= 0)
                return;
            // Compare mass deltas against a per-slice threshold instead of dividing for every cell.
            double changeThreshold = ChangeLimit * elapsed;

            int start = (int)((long)Grid.CellCount * slice / Slices);
            int end = (int)((long)Grid.CellCount * (slice + 1) / Slices);
            List<Element> elements = ElementLoader.elements;
            requestedCells.Clear();
            for (int cell = start; cell < end; cell++)
            {
                // The element index is a direct read; the element itself is only needed for heavy cells.
                ushort id = Grid.ElementIdx[cell];
                float mass = Grid.Mass[cell];
                byte world = Grid.WorldIdx[cell];
                bool same = id == previousElement[cell] && world == previousWorld[cell];
                if (!same && pendingRemovals.Count > 0)
                    pendingRemovals.Remove(cell);
                if (mass >= MassLimit)
                {
                    Element element = elements[id];
                    if (same && element.IsLiquid &&
                        Math.Abs((double)mass - previousMass[cell]) >= changeThreshold &&
                        (!pendingRemovals.TryGetValue(cell, out double requestedAt) || now - requestedAt >= RetryDelay))
                    {
                        RequestRemoval(cell, element.id, mass, world);
                        pendingRemovals[cell] = now;
                    }
                    else if (pendingRemovals.Count > 0 && !element.IsLiquid)
                        pendingRemovals.Remove(cell);
                }
                else if (pendingRemovals.Count > 0)
                    pendingRemovals.Remove(cell);

                previousMass[cell] = mass;
                previousElement[cell] = id;
                previousWorld[cell] = world;
            }
            sliceTime[slice] = now;
        }

        private void Capture(double now)
        {
            if (previousMass == null || previousMass.Length != Grid.CellCount)
            {
                previousMass = new float[Grid.CellCount];
                previousElement = new ushort[Grid.CellCount];
                previousWorld = new byte[Grid.CellCount];
            }
            pendingRemovals.Clear();
            for (int cell = 0; cell < Grid.CellCount; cell++)
            {
                previousMass[cell] = Grid.Mass[cell];
                previousElement[cell] = Grid.ElementIdx[cell];
                previousWorld[cell] = Grid.WorldIdx[cell];
            }
            for (int slice = 0; slice < Slices; slice++)
                sliceTime[slice] = now;
        }

        internal void RequestRemoval(int cell, SimHashes element, float mass, byte world)
        {
            Vector3 position = Grid.CellToPos(cell);
            bool dryRun = LiquidGuardOptions.DryRun;
            if (!dryRun)
            {
                RequestCellRemoval(cell, world);
                RequestCellRemoval(Grid.CellLeft(cell), world);
                RequestCellRemoval(Grid.CellRight(cell), world);
                RequestCellRemoval(Grid.CellAbove(cell), world);
                RequestCellRemoval(Grid.CellBelow(cell), world);
            }

            string message = dryRun
                ? $"Dry run detected {mass:N0} kg of {element} at cell {cell} in world {world}; no liquid was removed."
                : $"Requested removal of {mass:N0} kg of {element} at cell {cell} in world {world}.";
            Debug.LogWarning("[LiquidMassGuard] " + message);
            if (NotificationManager.Instance == null)
            {
                Debug.LogError("[LiquidMassGuard] Cannot show liquid runaway notification: notification manager is unavailable.");
                return;
            }

            var notification = new Notification("Runaway liquid detected", NotificationType.Bad,
                (notifications, data) => message + (dryRun
                    ? " Dry run is enabled; no liquid was removed."
                    : " The cell was changing rapidly. Liquid in adjacent tiles was also requested for removal.") +
                    " Click to view its location.",
                expires: false, custom_click_callback: data => Focus(world, position),
                show_dismiss_button: true);
            NotificationManager.Instance.AddNotification(notification);
        }

        private void RequestCellRemoval(int cell, byte world)
        {
            if (!Grid.IsValidCellInWorld(cell, world) || requestedCells.Contains(cell))
                return;
            Element element = Grid.Element[cell];
            float mass = Grid.Mass[cell];
            if (element == null || !element.IsLiquid || mass <= 0f)
                return;
            requestedCells.Add(cell);
            SimMessages.ConsumeMass(cell, element.id, mass, 0);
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
