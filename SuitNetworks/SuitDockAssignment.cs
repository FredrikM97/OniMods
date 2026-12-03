using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace SuitNetworks
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SuitDockAssignment : KMonoBehaviour, ISaveLoadable
    {
        private static readonly HashSet<SuitDockAssignment> spawnedDocks = new HashSet<SuitDockAssignment>();

        [Serialize]
        private string groupId = "";
        [Serialize]
        private string suitType = "";

        internal static IEnumerable<SuitDockAssignment> SpawnedDocks { get { return spawnedDocks; } }
        internal static int Revision { get; private set; }

        public string SuitType { get { return string.IsNullOrEmpty(suitType) ? "Atmo" : suitType; } }

        public string GroupId
        {
            get { return Network == null ? null : groupId; }
        }

        internal SuitNetwork Network { get { return SuitNetworkManager.Instance.Get(groupId); } }

        public void SetSuitType(string type)
        {
            if (string.IsNullOrEmpty(suitType))
            {
                suitType = string.IsNullOrEmpty(type) ? "Atmo" : type;
                Invalidate();
            }
        }

        public void SetGroup(string id)
        {
            string normalized = string.IsNullOrEmpty(id) ? "" : id;
            if (groupId != normalized &&
                (normalized.Length == 0 || SuitNetworkManager.Instance.Get(normalized) != null))
            {
                groupId = normalized;
                Invalidate();
            }
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (spawnedDocks.Add(this))
                Invalidate();
        }

        protected override void OnCleanUp()
        {
            if (spawnedDocks.Remove(this))
                Invalidate();
            base.OnCleanUp();
        }

        internal static void Invalidate()
        {
            Revision++;
        }

        internal static void Reset()
        {
            spawnedDocks.Clear();
            Invalidate();
        }

        internal static void UnassignGroup(string id)
        {
            if (string.IsNullOrEmpty(id))
                return;

            foreach (SuitDockAssignment assignment in spawnedDocks)
            {
                if (assignment != null && assignment.groupId == id)
                    assignment.SetGroup(null);
            }
        }
    }
}
