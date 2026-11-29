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

        protected override void OnSpawn()
        {
            base.OnSpawn();
            instance = this;
            SuitNetworkManager.Instance.Deserialize(savedGroups);
        }

        protected override void OnCleanUp()
        {
            if (instance == this)
                instance = null;
            base.OnCleanUp();
        }

        public static void Ensure()
        {
            if (instance != null)
                return;
            if (Game.Instance != null)
                instance = Game.Instance.gameObject.AddComponent<SuitWorldData>();
        }

        public static void SignalChanged()
        {
            Ensure();
            if (instance != null)
                instance.savedGroups = SuitNetworkManager.Instance.Serialize();
        }
    }
}
