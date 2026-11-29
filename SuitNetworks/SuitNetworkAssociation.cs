using UnityEngine;

namespace SuitNetworks
{
    public sealed class SuitNetworkAssociation : KMonoBehaviour
    {
        private string networkId;
        private string suitType;
        private bool wearingSuit;

        public string NetworkId { get { return networkId; } }

        public void SetNetwork(string type, string id)
        {
            networkId = SuitNetworkRules.NormalizeNetwork(id);
            suitType = SuitNetworkRules.NormalizeSuitType(type);
            wearingSuit = true;
        }

        public void Clear()
        {
            networkId = null;
            suitType = null;
            wearingSuit = false;
        }

        public bool IsWearingSuit { get { return wearingSuit; } }
        public string SuitType { get { return suitType; } }
    }
}
