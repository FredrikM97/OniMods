using System;
using System.Collections.Generic;
using HarmonyLib;
using KMod;
using Newtonsoft.Json;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;
using UnityEngine;

namespace DuplicantFootprints
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            GameApi.Validate();
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
            new POptions().RegisterOptions(this, typeof(FootprintsOptions));
            FootprintsOptions.Apply(POptions.ReadSettings<FootprintsOptions>() ?? new FootprintsOptions());
            Strings.Add("STRINGS.UI.OVERLAYS.DUPLICANTFOOTPRINTS.NAME", ModStrings.Title);
        }
    }

    internal static class ModStrings
    {
        internal const string Title = "Duplicant Footprints";
    }

    public enum HistoryWindow
    {
        [Option("1 cycle")]
        One = 1,
        [Option("5 cycles")]
        Five = 5,
        [Option("10 cycles")]
        Ten = 10
    }

    [ConfigFile(SharedConfigLocation: true)]
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class FootprintsOptions : IOptions
    {
        internal static int Cycles { get; private set; } = 5;

        [JsonProperty]
        [Option("History length",
            "Keep the current cycle and the previous cycles up to this limit. Reducing the limit permanently discards older history.")]
        public HistoryWindow History { get; set; } = HistoryWindow.Five;

        public IEnumerable<IOptionsEntry> CreateOptions()
        {
            return null;
        }

        public void OnOptionsChanged()
        {
            Apply(this);
            if (FootprintsHistory.Instance != null)
                FootprintsHistory.Instance.Prune();
        }

        internal static void Apply(FootprintsOptions options)
        {
            if (!Enum.IsDefined(typeof(HistoryWindow), options.History))
            {
                Debug.LogWarning("[DuplicantFootprints] Invalid history window; using 5 cycles.");
                options.History = HistoryWindow.Five;
            }
            Cycles = (int)options.History;
        }
    }
}
