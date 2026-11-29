using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;

namespace SuitNetworks
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
            SuitNetworkManager.EnsureInitialized();
            harmony.PatchAll();
        }
    }
}
