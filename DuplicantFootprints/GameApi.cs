using System;
using System.Reflection;
using HarmonyLib;

namespace DuplicantFootprints
{
    internal static class GameApi
    {
        private static readonly System.Action<OverlayScreen, OverlayModes.Mode> Register =
            AccessTools.MethodDelegate<System.Action<OverlayScreen, OverlayModes.Mode>>(
                RequireMethod(typeof(OverlayScreen), "RegisterMode", typeof(OverlayModes.Mode)));
        private static readonly System.Action<OverlayLegend, OverlayLegend.OverlayInfo, bool> Refresh =
            AccessTools.MethodDelegate<System.Action<OverlayLegend, OverlayLegend.OverlayInfo, bool>>(
                RequireMethod(typeof(OverlayLegend), "PopulateGeneratedLegend", typeof(OverlayLegend.OverlayInfo), typeof(bool)));
        private static readonly ConstructorInfo ToggleConstructor = RequireToggleConstructor();

        internal static void Validate()
        {
            if (Register == null || Refresh == null || ToggleConstructor == null)
                throw new InvalidOperationException("[DuplicantFootprints] Required overlay APIs are unavailable.");
        }

        internal static void RegisterOverlay(OverlayScreen screen, Overlay mode)
        {
            Register(screen, mode);
        }

        internal static void RefreshLegend(OverlayLegend legend, Overlay mode)
        {
            Refresh(legend, legend.GetOverlayInfo(mode), true);
        }

        internal static object CreateToggle()
        {
            return ToggleConstructor.Invoke(new object[]
            {
                ModStrings.Title, "overlay_suit", Overlay.ID, "", Action.NumActions,
                "Compare colony traffic, individual paths, and time spent.", ModStrings.Title
            });
        }

        private static MethodInfo RequireMethod(Type type, string name, params Type[] parameters)
        {
            return AccessTools.Method(type, name, parameters) ??
                throw new MissingMethodException("[DuplicantFootprints] Incompatible game API: " + type.Name + "." + name);
        }

        private static ConstructorInfo RequireToggleConstructor()
        {
            Type type = AccessTools.Inner(typeof(OverlayMenu), "OverlayToggleInfo") ??
                throw new TypeLoadException("[DuplicantFootprints] OverlayMenu.OverlayToggleInfo is unavailable.");
            return AccessTools.Constructor(type, new[]
            {
                typeof(string), typeof(string), typeof(HashedString), typeof(string),
                typeof(Action), typeof(string), typeof(string)
            }) ?? throw new MissingMethodException("[DuplicantFootprints] Overlay toggle constructor has changed.");
        }
    }
}
