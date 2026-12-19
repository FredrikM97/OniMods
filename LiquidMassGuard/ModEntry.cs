using System.Collections.Generic;
using HarmonyLib;
using KMod;
using Newtonsoft.Json;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;

namespace LiquidMassGuard
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
            new POptions().RegisterOptions(this, typeof(LiquidGuardOptions));
            (POptions.ReadSettings<LiquidGuardOptions>() ?? new LiquidGuardOptions()).OnOptionsChanged();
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

    [ConfigFile(SharedConfigLocation: true)]
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class LiquidGuardOptions : IOptions
    {
        internal static bool DryRun { get; private set; }

        [JsonProperty]
        [Option("Dry run",
            "Detect runaway liquid and show a warning without removing liquid. Disabled by default.")]
        public bool EnableDryRun { get; set; }

        public IEnumerable<IOptionsEntry> CreateOptions()
        {
            return null;
        }

        public void OnOptionsChanged()
        {
            DryRun = EnableDryRun;
        }
    }
}
