using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;

namespace NoMoreDispenserLoops
{
    /// <summary>Loads the mod and installs its Harmony patches.</summary>
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
        }
    }
}
