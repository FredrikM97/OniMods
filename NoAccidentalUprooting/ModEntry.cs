using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;

namespace NoAccidentalUprooting
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
        }
    }
}
