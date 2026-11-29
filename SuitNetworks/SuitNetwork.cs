using System;
using System.Collections.Generic;

namespace SuitNetworks
{
    [Serializable]
    public sealed class SuitNetwork
    {
        public string Id;
        public string Name;
        public string SuitType;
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
            DefaultPermission = SuitPermission.Allow;
        }

        public bool IsAllowed(string duplicantId)
        {
            SuitPermission? overridePermission = null;
            if (!string.IsNullOrEmpty(duplicantId) && Overrides.TryGetValue(duplicantId, out SuitPermission value))
                overridePermission = value;
            return SuitNetworkRules.IsAllowed(DefaultPermission, overridePermission);
        }
    }
}
