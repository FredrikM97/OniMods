using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SuitNetworks
{
    public sealed class SuitNetworkManager
    {
        private static SuitNetworkManager instance;
        private readonly Dictionary<string, Dictionary<string, SuitNetwork>> networksByType =
            new Dictionary<string, Dictionary<string, SuitNetwork>>(StringComparer.Ordinal);

        public static SuitNetworkManager Instance
        {
            get
            {
                EnsureInitialized();
                return instance;
            }
        }

        public static void EnsureInitialized()
        {
            if (instance == null)
                instance = new SuitNetworkManager();
        }

        public static void Clear()
        {
            EnsureInitialized();
            instance.networksByType.Clear();
            SuitWorldData.SignalChanged();
        }

        public IReadOnlyList<SuitNetwork> NetworksFor(string suitType)
        {
            if (networksByType.TryGetValue(suitType, out Dictionary<string, SuitNetwork> networks))
                return networks.Values.OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase).ToList();
            return new List<SuitNetwork>();
        }

        public SuitNetwork Get(string suitType, string id)
        {
            if (string.IsNullOrEmpty(suitType) || string.IsNullOrEmpty(id))
                return null;
            if (networksByType.TryGetValue(suitType, out Dictionary<string, SuitNetwork> networks))
            {
                networks.TryGetValue(id, out SuitNetwork network);
                return network;
            }
            return null;
        }

        public SuitNetwork Create(string suitType, string name)
        {
            string id = Guid.NewGuid().ToString("N");
            var network = new SuitNetwork(id, string.IsNullOrWhiteSpace(name) ? "Suit Network" : name.Trim());
            network.SuitType = suitType;
            if (!networksByType.TryGetValue(suitType, out Dictionary<string, SuitNetwork> networks))
            {
                networks = new Dictionary<string, SuitNetwork>(StringComparer.Ordinal);
                networksByType[suitType] = networks;
            }
            networks[id] = network;
            Changed();
            return network;
        }

        public void Rename(string suitType, string id, string name)
        {
            SuitNetwork network = Get(suitType, id);
            if (network != null)
            {
                network.Name = string.IsNullOrWhiteSpace(name) ? network.Name : name.Trim();
                Changed();
            }
        }

        public void Delete(string suitType, string id)
        {
            if (!string.IsNullOrEmpty(suitType) && !string.IsNullOrEmpty(id) &&
                networksByType.TryGetValue(suitType, out Dictionary<string, SuitNetwork> networks) &&
                networks.Remove(id))
            {
                if (networks.Count == 0)
                    networksByType.Remove(suitType);
                Changed();
            }
        }

        public void SetDefaultPermission(string suitType, string id, SuitPermission permission)
        {
            SuitNetwork network = Get(suitType, id);
            if (network != null)
            {
                network.DefaultPermission = permission;
                Changed();
            }
        }

        public void SetOverride(string suitType, string id, string duplicantId, SuitPermission? permission)
        {
            SuitNetwork network = Get(suitType, id);
            if (network == null || string.IsNullOrEmpty(duplicantId))
                return;
            if (permission.HasValue)
                network.Overrides[duplicantId] = permission.Value;
            else
                network.Overrides.Remove(duplicantId);
            Changed();
        }

        public string Serialize()
        {
            var all = new List<SuitNetwork>();
            foreach (Dictionary<string, SuitNetwork> networks in networksByType.Values)
                all.AddRange(networks.Values);
            return JsonConvert.SerializeObject(all);
        }

        public void Deserialize(string json)
        {
            networksByType.Clear();
            if (string.IsNullOrWhiteSpace(json))
                return;
            try
            {
                foreach (SuitNetwork network in JsonConvert.DeserializeObject<List<SuitNetwork>>(json) ?? new List<SuitNetwork>())
                {
                    if (!string.IsNullOrEmpty(network.SuitType) && !string.IsNullOrEmpty(network.Id))
                    {
                        if (!networksByType.TryGetValue(network.SuitType, out Dictionary<string, SuitNetwork> networks))
                        {
                            networks = new Dictionary<string, SuitNetwork>(StringComparer.Ordinal);
                            networksByType[network.SuitType] = networks;
                        }
                        if (!networks.ContainsKey(network.Id))
                            networks[network.Id] = network;
                    }
                }
            }
            catch
            {
                networksByType.Clear();
            }
            Changed();
        }

        private void Changed()
        {
            SuitWorldData.SignalChanged();
        }
    }
}
