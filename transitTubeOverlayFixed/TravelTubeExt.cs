namespace TransitTubeOverlay
{
    using System.Collections.Generic;

    public static class TravelTubeExt
    {
        // The overlay reads this for every visible tube each frame, and only exit tubes are ever
        // marked. A plain set avoids ConditionalWeakTable's lock and per-entry GC ephemeron.
        // Main thread only: written from partitioner callbacks and read by the overlay.
        private static readonly HashSet<TravelTube> validExitOnly = new HashSet<TravelTube>();

        public static bool GetIsValidExitOnly(this TravelTube tube)
        {
            return validExitOnly.Count != 0 && validExitOnly.Contains(tube);
        }

        public static void SetIsValidExitOnly(this TravelTube tube, bool value)
        {
            if (value)
                validExitOnly.Add(tube);
            else if (validExitOnly.Count != 0)
                validExitOnly.Remove(tube);
        }

        internal static void Clear()
        {
            validExitOnly.Clear();
        }
    }
}
