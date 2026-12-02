using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Database;
using UnityEngine;

namespace SolarPanelAutoClearing
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
            new PLocalization().Register(typeof(ModEntry).Assembly);
        }
    }

    [HarmonyPatch(typeof(SolarPanelConfig), nameof(SolarPanelConfig.DoPostConfigureComplete))]
    internal static class SolarPanelConfigPatch
    {
        private static void Postfix(GameObject go)
        {
            go.AddOrGet<AutoDig>();
            go.AddOrGet<CopyBuildingSettings>();
            RangeVisualizer range = go.AddOrGet<RangeVisualizer>();
            range.RangeMin = new Vector2I(-3, 1);
            range.RangeMax = new Vector2I(3, 3);
            range.TestLineOfSight = false;
            range.BlockingCb = cell => false;
        }
    }
}
