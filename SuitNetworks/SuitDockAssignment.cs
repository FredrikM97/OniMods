using KSerialization;
using UnityEngine;

namespace SuitNetworks
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SuitDockAssignment : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private string groupId = "";
        [Serialize]
        private string suitType = "";

        public string SuitType { get { return string.IsNullOrEmpty(suitType) ? "Atmo" : suitType; } }

        public string GroupId
        {
            get { return SuitNetworkManager.Instance.Get(groupId) == null ? null : groupId; }
        }

        public void SetSuitType(string type)
        {
            if (string.IsNullOrEmpty(suitType))
                suitType = string.IsNullOrEmpty(type) ? "Atmo" : type;
        }

        public void SetGroup(string id)
        {
            if (string.IsNullOrEmpty(id) || SuitNetworkManager.Instance.Get(id) != null)
                groupId = string.IsNullOrEmpty(id) ? "" : id;
        }

        internal static void UnassignGroup(string id)
        {
            if (string.IsNullOrEmpty(id))
                return;

            for (int i = 0; i < Components.BuildingCompletes.Count; i++)
            {
                BuildingComplete building = Components.BuildingCompletes[i];
                SuitDockAssignment assignment = building == null
                    ? null
                    : building.GetComponent<SuitDockAssignment>();
                if (assignment != null && assignment.groupId == id)
                    assignment.SetGroup(null);
            }
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (string.IsNullOrEmpty(suitType))
                suitType = "Atmo";
            if (!string.IsNullOrEmpty(groupId) && SuitNetworkManager.Instance.Get(groupId) == null)
                groupId = "";
        }
    }
}
