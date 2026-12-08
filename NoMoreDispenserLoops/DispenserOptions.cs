using System.Collections.Generic;
using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace NoMoreDispenserLoops
{
    [ConfigFile(SharedConfigLocation: true)]
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class DispenserOptions : IOptions
    {
        internal static volatile bool PreventConveyorLoops;
        internal static bool SeparateDispenserPriority;

        [JsonProperty]
        [Option("Prevent conveyor chute loops",
            "Prevent conveyor loaders from collecting debris on protected dispenser tiles when a connected chute can drop it back onto the same tile. Disabled by default.")]
        public bool PreventConveyorChuteLoops { get; set; }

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
            PreventConveyorLoops = PreventConveyorChuteLoops;
        }
    }
}
