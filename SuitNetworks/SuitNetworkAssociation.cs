using System;
using KSerialization;
using UnityEngine;

namespace SuitNetworks
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SuitNetworkAssociation : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private string networkId;
        [Serialize]
        private string suitType;
        [Serialize]
        private bool wearingSuit;
        private int duplicantId = -1;

        public string NetworkId
        {
            get { return SuitNetworkManager.Instance.Get(networkId) == null ? null : networkId; }
        }

        public void SetNetwork(string type, string id)
        {
            networkId = SuitNetworkRules.NormalizeNetwork(id);
            suitType = SuitNetworkRules.NormalizeSuitType(type);
            wearingSuit = true;
            TrackPickup();
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.Died, OnDied);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            KPrefabID prefabId = GetComponent<KPrefabID>();
            if (prefabId != null)
            {
                duplicantId = prefabId.InstanceID;
                if (prefabId.HasTag(GameTags.Dead))
                {
                    OnDied(null);
                    return;
                }
            }
            if (wearingSuit)
                TrackPickup();
        }

        private void OnDied(object data)
        {
            SuitNetworkManager.ForgetDuplicant(duplicantId);
            Clear();
        }

        private void TrackPickup()
        {
            KPrefabID prefabId = GetComponent<KPrefabID>();
            if (prefabId != null)
            {
                duplicantId = prefabId.InstanceID;
                SuitNetworkNavigation.RecordPickup(duplicantId, suitType, networkId);
            }
        }

        public void Clear()
        {
            networkId = null;
            suitType = null;
            wearingSuit = false;
            SuitNetworkNavigation.ForgetPickup(duplicantId);
        }

        public bool IsWearingSuit { get { return wearingSuit; } }
        public string SuitType { get { return suitType; } }

        internal bool RequiresMatchingDock
        {
            get { return wearingSuit && NetworkId != null; }
        }

        protected override void OnCleanUp()
        {
            Clear();
            base.OnCleanUp();
        }

        internal bool CanReturnTo(SuitDockAssignment destination)
        {
            if (!wearingSuit)
                return true;

            string destinationType = destination == null ? "Atmo" : destination.SuitType;
            string destinationGroup = destination == null ? null : destination.GroupId;
            return string.Equals(suitType, destinationType, StringComparison.Ordinal) &&
                string.Equals(NetworkId, destinationGroup, StringComparison.Ordinal);
        }
    }
}
