using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Database;
using UnityEngine;

namespace AutoPrinterceptor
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

    [HarmonyPatch(typeof(HijackedHeadquartersConfig), nameof(HijackedHeadquartersConfig.DoPostConfigureComplete))]
    internal static class PrinterceptorConfigPatch
    {
        private static void Postfix(GameObject go)
        {
            go.AddOrGet<AutoIntercept>();
        }
    }

    [HarmonyPatch(typeof(SelectTool), nameof(SelectTool.Select))]
    internal static class SelectToolPatch
    {
        private static bool Prefix(KSelectable new_selected)
        {
            return !AutoIntercept.SuppressDeselect || new_selected != null;
        }
    }
}
