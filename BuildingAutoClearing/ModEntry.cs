using System;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Database;
using UnityEngine;

namespace BuildingAutoClearing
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

    [HarmonyPatch(typeof(Assets), nameof(Assets.AddBuildingDef))]
    internal static class BuildingRegistration
    {
        private static void Postfix(BuildingDef def)
        {
            if (!AutoClear.Supports(def))
                return;
            GameObject prefab = def.BuildingComplete;
            if (prefab == null)
                throw new InvalidOperationException("[BuildingAutoClearing] Completed building prefab is missing.");
            prefab.AddOrGet<AutoClear>();
            prefab.AddOrGet<Prioritizable>();
            prefab.AddOrGet<CopyBuildingSettings>();
        }
    }
}
