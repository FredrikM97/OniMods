using HarmonyLib;

namespace NoAccidentalUprooting
{
    internal static class PlantUprootProtection
    {
        internal static bool IsBlockedBySolidTile(Uprootable plant)
        {
            if (plant == null)
                return false;

            int cell = Grid.PosToCell(plant);
            return Grid.IsValidCell(cell) && Grid.Solid[cell];
        }
    }

    [HarmonyPatch(typeof(Uprootable), nameof(Uprootable.MarkForDig))]
    internal static class PreventCoveredPlantMarkForDigPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(Uprootable __instance)
        {
            return !PlantUprootProtection.IsBlockedBySolidTile(__instance);
        }
    }

    [HarmonyPatch(typeof(Uprootable), nameof(Uprootable.Dig))]
    internal static class PreventCoveredPlantImmediateDigPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(Uprootable __instance)
        {
            return !PlantUprootProtection.IsBlockedBySolidTile(__instance);
        }
    }
}
