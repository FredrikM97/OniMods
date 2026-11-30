using System.Collections.Generic;
using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace SuitNetworks
{
    [ConfigFile(SharedConfigLocation: true)]
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SuitNetworksOptions : IOptions
    {
        internal static volatile bool AllowGroupedSuitDrops = true;

        [JsonProperty]
        [Option("Allow dropping grouped suits",
            "Allow duplicants to drop a grouped suit at an Always permitted checkpoint with a dock in the " +
            "pickup group when no matching vacancy is available. Enabled by default. " +
            "Vacancy required checkpoints still need a matching vacant dock. Worn-out suits can still be returned " +
            "to a matching vacant dock and dropped there. Unassigned pickups are unaffected. " +
            "Disabling this option requires a matching vacancy at every checkpoint.")]
        public bool AllowDroppingGroupedSuits { get; set; } = true;

        public IEnumerable<IOptionsEntry> CreateOptions()
        {
            return null;
        }

        public void OnOptionsChanged()
        {
            AllowGroupedSuitDrops = AllowDroppingGroupedSuits;
        }
    }
}
