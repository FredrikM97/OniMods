using System.Collections.Generic;
using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace NoMoreDispenserLoops
{
    [ConfigFile(SharedConfigLocation: true)]
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class DispenserOptions : IOptions
    {
        internal static bool SeparateDispenserPriority;

        [JsonProperty]
        [Option("Separate dispenser priority",
            "Give Automatic Dispenser deliveries their own Duplicant priority instead of using Storing. Enabled by default; restart required.")]
        [RestartRequired]
        public bool SeparatePriority { get; set; } = true;

        public IEnumerable<IOptionsEntry> CreateOptions()
        {
            return null;
        }

        public void OnOptionsChanged()
        {
        }
    }
}
