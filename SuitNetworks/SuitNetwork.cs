using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace SuitNetworks
{
    [Serializable]
    public sealed class SuitNetwork
    {
        public string Id;
        public string Name;
        [JsonProperty("SuitType", NullValueHandling = NullValueHandling.Ignore)]
        public string LegacySuitType;
        public SuitPermission DefaultPermission;
        public Dictionary<string, SuitPermission> Overrides =
            new Dictionary<string, SuitPermission>(StringComparer.Ordinal);

        public SuitNetwork()
        {
        }

        public SuitNetwork(string id, string name)
        {
            Id = id;
            Name = name;
            DefaultPermission = SuitPermission.Disallow;
        }

        public bool IsAllowed(string duplicantId)
        {
            return SuitNetworkRules.IsAllowed(DefaultPermission, GetOverride(duplicantId));
        }

        internal SuitPermission? GetOverride(string duplicantId)
        {
            if (!string.IsNullOrEmpty(duplicantId) && Overrides.TryGetValue(duplicantId, out SuitPermission value))
                return value;
            return null;
        }
    }
}
