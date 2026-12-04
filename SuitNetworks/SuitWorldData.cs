using System.Runtime.Serialization;
using KSerialization;
using UnityEngine;

namespace SuitNetworks
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SuitWorldData : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private string savedGroups = "";

        private static SuitWorldData instance;
        private bool loaded;
        private bool dirty;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            SuitNetworkNavigation.BeginWorld();
            instance = this;
            SuitNetworkManager.Instance.Deserialize(savedGroups);
            loaded = true;
            dirty = true;
        }

        [OnSerializing]
        private void OnSerialize()
        {
            if (!loaded)
                return;
            SuitNetworkManager.Instance.PruneDuplicants();
            if (dirty)
            {
                savedGroups = SuitNetworkManager.Instance.Serialize();
                dirty = false;
            }
        }

        protected override void OnCleanUp()
        {
            if (instance == this)
            {
                instance = null;
                SuitNetworkNavigation.Clear();
            }
            base.OnCleanUp();
        }

        internal static void Reset()
        {
            instance = null;
        }

        public static void Ensure()
        {
            if (instance != null)
                return;
            if (SaveGame.Instance != null)
                instance = SaveGame.Instance.GetComponent<SuitWorldData>();
        }

        public static void SignalChanged()
        {
            Ensure();
            if (instance != null && instance.loaded)
                instance.dirty = true;
        }
    }
}
