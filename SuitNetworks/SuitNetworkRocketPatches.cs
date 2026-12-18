using HarmonyLib;

namespace SuitNetworks
{
    // Pilots must reach the control station to launch, so their boarding trip ends there
    // instead of just inside the door. The route then has to pass the rocket's checkpoints.
    [HarmonyPatch(typeof(RocketPassengerMonitor.Instance), nameof(RocketPassengerMonitor.Instance.SetMoveTarget))]
    internal static class PilotBoardingTargetPatch
    {
        internal static void Prefix(RocketPassengerMonitor.Instance __instance, ref int cell)
        {
            if (!SuitNetworkNavigation.HasGroups || !Grid.IsValidCell(cell) ||
                !SuitNetworkNavigation.IsRocketInterior(Grid.WorldIdx[cell]))
                return;
            MinionResume resume = __instance.GetComponent<MinionResume>();
            if (resume == null || !resume.HasPerk(Db.Get().SkillPerks.CanUseRocketControlStation))
                return;
            int rocket = Grid.WorldIdx[cell];
            foreach (RocketControlStation station in Components.RocketControlStations.Items)
            {
                if (station != null && station.GetMyWorldId() == rocket)
                {
                    cell = Grid.PosToCell(station);
                    return;
                }
            }
        }
    }
}
