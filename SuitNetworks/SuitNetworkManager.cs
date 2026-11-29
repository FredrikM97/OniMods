using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SuitNetworks
{
    public sealed class SuitNetworkManager
    {
        private static SuitNetworkManager instance;
        private readonly Dictionary<string, SuitNetwork> networks =
            new Dictionary<string, SuitNetwork>(StringComparer.Ordinal);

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
            instance.networks.Clear();
            SuitWorldData.SignalChanged();
        }

        public IReadOnlyList<SuitNetwork> Networks
        {
            get { return networks.Values.OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase).ToList(); }
        }

        public SuitNetwork Get(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            networks.TryGetValue(id, out SuitNetwork network);
            return network;
        }

        public SuitNetwork Create(string name)
        {
            string id = Guid.NewGuid().ToString("N");
            var network = new SuitNetwork(id, string.IsNullOrWhiteSpace(name) ? "Suit Network" : name.Trim());
            networks[id] = network;
            Changed();
            return network;
        }

        public void Rename(string id, string name)
        {
            SuitNetwork network = Get(id);
            if (network != null)
            {
                network.Name = string.IsNullOrWhiteSpace(name) ? network.Name : name.Trim();
                Changed();
            }
        }

        public void Delete(string id)
        {
            if (!string.IsNullOrEmpty(id) && networks.ContainsKey(id))
            {
                SuitDockAssignment.UnassignGroup(id);
                networks.Remove(id);
                Changed();
            }
        }

        public void SetDefaultPermission(string id, SuitPermission permission)
        {
            SuitNetwork network = Get(id);
            if (network != null)
            {
                network.DefaultPermission = permission;
                List<string> redundantOverrides = network.Overrides
                    .Where(entry => entry.Value == permission)
                    .Select(entry => entry.Key)
                    .ToList();
                foreach (string duplicantId in redundantOverrides)
                    network.Overrides.Remove(duplicantId);
                Changed();
            }
        }

        public void SetOverride(string id, string duplicantId, SuitPermission? permission)
        {
            SuitNetwork network = Get(id);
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
            return JsonConvert.SerializeObject(networks.Values.ToList());
        }

        public void Deserialize(string json)
        {
            networks.Clear();
            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    IEnumerable<SuitNetwork> loaded = JsonConvert.DeserializeObject<List<SuitNetwork>>(json)
                        ?? new List<SuitNetwork>();
                    foreach (SuitNetwork network in loaded
                        .Where(n => n != null && !string.IsNullOrEmpty(n.Id))
                        .OrderBy(n => n.LegacySuitType, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase))
                    {
                        if (networks.ContainsKey(network.Id))
                            continue;

                        if (string.IsNullOrWhiteSpace(network.Name))
                            network.Name = "Suit Network";
                        if (!usedNames.Add(network.Name))
                        {
                            string baseName = network.Name;
                            string legacyType = SuitNetworkRules.NormalizeSuitType(network.LegacySuitType);
                            string candidate = baseName + " (" + legacyType + ")";
                            int suffix = 2;
                            while (usedNames.Contains(candidate))
                                candidate = baseName + " (" + legacyType + " " + suffix++ + ")";
                            network.Name = candidate;
                            usedNames.Add(candidate);
                        }

                        network.LegacySuitType = null;
                        networks.Add(network.Id, network);
                    }
                }
                catch
                {
                    networks.Clear();
                }
            }
            Changed();
        }

        private void Changed()
        {
            SuitWorldData.SignalChanged();
        }
    }
}
