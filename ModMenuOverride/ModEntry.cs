using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using System.Collections.Generic;

namespace ModMenuOverride
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
        }
    }

    [HarmonyPatch(typeof(ModsScreen), "BuildDisplay")]
    internal static class BuildDisplayPatch
    {
        private static void Prefix(ref List<ModMenuTabs.TitleChange> __state)
        {
            __state = ModMenuTabs.HighlightLocalOverrides();
        }

        private static void Postfix(ModsScreen __instance,
            List<ModMenuTabs.TitleChange> __state)
        {
            ModMenuTabs.RestoreTitles(__state);
            ModMenuTabs.EnsureTabs(__instance);
        }
    }

    [HarmonyPatch(typeof(ModsScreen), "ShouldDisplayMod")]
    internal static class ShouldDisplayModPatch
    {
        private static void Postfix(Mod mod, ref bool __result)
        {
            ModMenuTabs.FilterResult(mod, ref __result);
        }
    }

    [HarmonyPatch(typeof(Manager), nameof(Manager.Load))]
    internal static class ManagerLoadPatch
    {
        private static void Prefix(Manager __instance, ref System.Collections.Generic.List<Mod> __state)
        {
            System.Collections.Generic.List<Mod> mods = __instance.mods;
            if (mods == null)
                return;

            var filtered = new System.Collections.Generic.List<Mod>(mods.Count);
            foreach (Mod mod in mods)
            {
                if (!ModMenuTabs.IsOverriddenByLocal(mod, mods))
                    filtered.Add(mod);
            }

            if (filtered.Count == mods.Count)
                return;

            __state = mods;
            __instance.mods = filtered;
        }

        private static void Finalizer(Manager __instance,
            System.Collections.Generic.List<Mod> __state)
        {
            if (__state != null)
                __instance.mods = __state;
        }
    }
}
