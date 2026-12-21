using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using System.Collections.Generic;
using UnityEngine;

namespace ModMenuOverride
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
            LoadOrderWarning.Check(mod, ModMenuTabs.GetMods());
        }
    }

    [HarmonyPatch(typeof(ModsScreen), "BuildDisplay")]
    internal static class BuildDisplayPatch
    {
        internal static void Postfix(ModsScreen __instance, System.Collections.IEnumerable ___displayedMods)
        {
            ModMenuTabs.HighlightOverrides(___displayedMods);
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

    [HarmonyPatch(typeof(ModsScreen), "OnToggleClicked")]
    internal static class ToggleModPatch
    {
        internal static void Postfix(ModsScreen __instance)
        {
            ModMenuTabs.RefreshDisplay(__instance);
        }
    }

    [HarmonyPatch(typeof(Mod), nameof(Mod.IsEnabledForActiveDlc))]
    internal static class EnabledModPatch
    {
        internal static void Postfix(Mod __instance, ref bool __result)
        {
            if (__result && ModMenuTabs.IsOverriddenByLocal(__instance, ModMenuTabs.GetMods()))
                __result = false;
        }
    }

    // Subscribe, Update and Unsubscribe change the mod list in place, then call Update(object).
    [HarmonyPatch(typeof(Manager), nameof(Manager.Update), typeof(object))]
    internal static class ModListChangedPatch
    {
        internal static void Prefix()
        {
            ModMenuTabs.InvalidateCopyIndex();
        }
    }

    [HarmonyPatch(typeof(MainMenu), "OnSpawn")]
    internal static class MainMenuPatch
    {
        private static void Postfix(MainMenu __instance)
        {
            LoadOrderWarning.Show(__instance.gameObject);
        }
    }

    internal static class LoadOrderWarning
    {
        private static string pendingWarning;
        private static Mod owner;

        internal static void Check(Mod modMenuOverride, IEnumerable<Mod> mods)
        {
            owner = modMenuOverride;
            var conflicts = new List<string>();
            ModMenuTabs.CopyIndex index = ModMenuTabs.RefreshCopyIndex(mods);
            if (mods != null)
            {
                foreach (Mod mod in mods)
                {
                    if (mod.loaded_content != 0 && ModMenuTabs.IsOverriddenByLocal(mod, index))
                        conflicts.Add(mod.title);
                }
            }
            pendingWarning = conflicts.Count == 0 ? null :
                "Subscribed copies loaded before Mod Menu Override:\n\n" +
                string.Join("\n", conflicts) +
                "\n\nBoth copies may be running. Move Mod Menu Override above both copies " +
                "in the mod list, then restart the game before loading a colony.";
            if (pendingWarning != null)
                Debug.LogWarning("[Mod Menu Override] " + pendingWarning);
        }

        internal static void Show(GameObject parent)
        {
            if (pendingWarning == null)
                return;
            Manager.Dialog(parent, title: "Mod Menu Override: restart required",
                text: pendingWarning, confirm_text: "Move first and restart",
                on_confirm: () => MoveFirstAndRestart(parent), cancel_text: "Not now");
            pendingWarning = null;
        }

        private static void MoveFirstAndRestart(GameObject parent)
        {
            Manager manager = Global.Instance.modManager;
            int index = manager.mods.IndexOf(owner);
            if (index < 0)
            {
                ShowError(parent, "Could not find Mod Menu Override in the mod list.");
                return;
            }
            if (index > 0)
                // Reinsert places the mod after the target; -1 means the start.
                manager.Reinsert(index, -1, false, parent);
            if (!manager.Save())
            {
                ShowError(parent, "Could not save the mod order. The game has not restarted.");
                return;
            }
            App.instance.Restart();
        }

        private static void ShowError(GameObject parent, string message)
        {
            Debug.LogError("[Mod Menu Override] " + message);
            Manager.Dialog(parent, title: "Mod Menu Override", text: message);
        }
    }
}
