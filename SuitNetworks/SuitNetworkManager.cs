using System;
using System.Collections.Generic;
using System.Globalization;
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
            SuitNetworkNavigation.Clear();
            SuitDockAssignment.Invalidate();
            SuitWorldData.SignalChanged();
        }

        internal static void Reset()
        {
            instance = null;
            SuitNetworkNavigation.Clear();
        }

        public IReadOnlyList<SuitNetwork> Networks
        {
            get { return networks.Values.OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase).ToList(); }
        }

        internal bool HasNetworks { get { return networks.Count != 0; } }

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
            var usedNames = new HashSet<string>(networks.Values.Select(n => n.Name), StringComparer.OrdinalIgnoreCase);
            string uniqueName = ReserveUniqueName(
                string.IsNullOrWhiteSpace(name) ? "Suit Network" : name.Trim(), usedNames);
            var network = new SuitNetwork(id, uniqueName);
            networks[id] = network;
            Changed(updateAccess: true);
            return network;
        }

        public bool TryRename(string id, string name, out string error)
        {
            error = null;
            SuitNetwork network = Get(id);
            if (network == null)
            {
                error = "This suit group no longer exists.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Enter a group name.";
                return false;
            }
            string trimmed = name.Trim();
            if (networks.Values.Any(other => other != network &&
                string.Equals(other.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            {
                error = "A suit group named \"" + trimmed + "\" already exists.";
                return false;
            }
            if (network.Name == trimmed)
                return true;
            network.Name = trimmed;
            Changed();
            return true;
        }

        public void Delete(string id)
        {
            if (!string.IsNullOrEmpty(id) && networks.ContainsKey(id))
            {
                SuitDockAssignment.UnassignGroup(id);
                networks.Remove(id);
                Changed(updateAccess: true);
            }
        }

        public void SetDefaultPermission(string id, SuitPermission permission)
        {
            SuitNetwork network = Get(id);
            if (network != null)
            {
                bool changed = network.DefaultPermission != permission;
                network.DefaultPermission = permission;
                List<string> redundantOverrides = null;
                foreach (KeyValuePair<string, SuitPermission> entry in network.Overrides)
                {
                    if (entry.Value != permission)
                        continue;
                    if (redundantOverrides == null)
                        redundantOverrides = new List<string>();
                    redundantOverrides.Add(entry.Key);
                }
                if (redundantOverrides != null)
                {
                    foreach (string duplicantId in redundantOverrides)
                        network.Overrides.Remove(duplicantId);
                    changed = true;
                }
                if (changed)
                    Changed(updateAccess: true);
            }
        }

        public void SetOverride(string id, string duplicantId, SuitPermission? permission)
        {
            SuitNetwork network = Get(id);
            if (network == null || string.IsNullOrEmpty(duplicantId))
                return;
            if (permission.HasValue)
            {
                if (network.Overrides.TryGetValue(duplicantId, out SuitPermission current) &&
                    current == permission.Value)
                    return;
                network.Overrides[duplicantId] = permission.Value;
            }
            else if (!network.Overrides.Remove(duplicantId))
                return;
            Changed(updateAccess: true);
        }

        public string Serialize()
        {
            return JsonConvert.SerializeObject(networks.Values.ToList());
        }

        internal static void ForgetDuplicant(int duplicantId)
        {
            string id = SuitNetworkRules.GetDuplicantId(duplicantId);
            if (instance == null || id == null)
                return;
            bool changed = false;
            foreach (SuitNetwork network in instance.networks.Values)
                changed |= network.Overrides.Remove(id);
            if (changed)
                instance.Changed(updateAccess: true);
        }

        internal void PruneDuplicants()
        {
            List<string> expired = null;
            bool changed = false;
            foreach (SuitNetwork network in networks.Values)
            {
                foreach (string id in network.Overrides.Keys)
                {
                    if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out int instanceId) ||
                        SuitNetworkRules.GetDuplicantId(instanceId) != id)
                        continue;
                    KPrefabID prefab = KPrefabIDTracker.Get().GetInstance(instanceId);
                    if (prefab != null && !prefab.HasTag(GameTags.Dead))
                        continue;
                    if (expired == null)
                        expired = new List<string>();
                    expired.Add(id);
                }
                if (expired == null || expired.Count == 0)
                    continue;
                foreach (string id in expired)
                    network.Overrides.Remove(id);
                expired.Clear();
                changed = true;
            }
            if (changed)
                Changed(updateAccess: true);
        }

        internal SuitPermission? CycleOverride(string id, string duplicantId)
        {
            SuitNetwork network = Get(id);
            if (network == null || string.IsNullOrEmpty(duplicantId))
                return null;

            SuitPermission? current = network.GetOverride(duplicantId);
            SuitPermission oppositeDefault = network.DefaultPermission == SuitPermission.Allow
                ? SuitPermission.Disallow
                : SuitPermission.Allow;
            SuitPermission? next = !current.HasValue || current == network.DefaultPermission
                ? oppositeDefault
                : (SuitPermission?)null;
            SetOverride(id, duplicantId, next);
            return next;
        }

        public void Deserialize(string json)
        {
            var restored = new Dictionary<string, SuitNetwork>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(json))
            {
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var reservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<SuitNetwork> loaded = JsonConvert.DeserializeObject<List<SuitNetwork>>(json)
                    ?? throw new JsonSerializationException("Suit Networks save data must contain a group list.");
                foreach (SuitNetwork network in loaded)
                {
                    if (network == null || string.IsNullOrWhiteSpace(network.Id))
                        throw new JsonSerializationException("Suit Networks save data contains a group without an ID.");
                    network.Name = string.IsNullOrWhiteSpace(network.Name) ? "Suit Network" : network.Name.Trim();
                    reservedNames.Add(network.Name);
                }

                foreach (SuitNetwork network in loaded
                    .OrderBy(n => n.LegacySuitType, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (restored.ContainsKey(network.Id))
                        throw new JsonSerializationException("Suit Networks save data contains a duplicate group ID: " + network.Id);
                    if (network.Overrides == null)
                        throw new JsonSerializationException("Suit Networks group has no permission overrides.");

                    network.Name = ReserveUniqueName(network.Name, usedNames, reservedNames, network.LegacySuitType);
                    network.LegacySuitType = null;
                    restored.Add(network.Id, network);
                }
            }
            networks.Clear();
            foreach (KeyValuePair<string, SuitNetwork> entry in restored)
                networks.Add(entry.Key, entry.Value);
            SuitDockAssignment.Invalidate();
            Changed(updateAccess: true);
        }

        private static string ReserveUniqueName(string name, HashSet<string> usedNames,
            HashSet<string> reservedNames = null, string legacySuitType = null)
        {
            if (usedNames.Add(name))
                return name;

            string typePrefix = string.IsNullOrEmpty(legacySuitType) ? "" : legacySuitType + " ";
            string candidate = typePrefix.Length == 0 ? name : name + " (" + legacySuitType + ")";
            int suffix = 2;
            while (usedNames.Contains(candidate) || (reservedNames != null && reservedNames.Contains(candidate)))
                candidate = name + " (" + typePrefix + suffix++ + ")";
            usedNames.Add(candidate);
            return candidate;
        }

        private void Changed(bool updateAccess = false)
        {
            if (updateAccess)
                SuitNetworkNavigation.SetGroups(networks.Values);
            SuitWorldData.SignalChanged();
        }
    }
}
