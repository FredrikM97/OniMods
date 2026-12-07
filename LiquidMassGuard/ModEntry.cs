using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;

namespace LiquidMassGuard
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
        }
    }

    [HarmonyPatch(typeof(SaveGame), "OnPrefabInit")]
    internal static class GuardRegistration
    {
        private static void Postfix(SaveGame __instance)
        {
            __instance.gameObject.AddOrGet<LiquidGuard>();
        }
    }
}
