using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;

namespace SuitNetworks
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
            new POptions().RegisterOptions(this, typeof(SuitNetworksOptions));
            (POptions.ReadSettings<SuitNetworksOptions>() ?? new SuitNetworksOptions()).OnOptionsChanged();
            SuitNetworkManager.EnsureInitialized();
        }
    }
}
