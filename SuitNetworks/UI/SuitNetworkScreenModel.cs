using System.Collections.Generic;

namespace SuitNetworks
{
    internal sealed class SuitNetworkScreenModel
    {
        private readonly SuitDockAssignment assignment;

        internal SuitNetworkScreenModel()
        {
        }

        internal SuitNetworkScreenModel(SuitDockAssignment assignment)
        {
            this.assignment = assignment;
        }

        internal string AssignedNetworkId { get { return assignment == null ? null : assignment.GroupId; } }

        internal SuitNetwork AssignedNetwork
        {
            get { return SuitNetworkManager.Instance.Get(AssignedNetworkId); }
        }

        internal IReadOnlyList<SuitNetwork> Networks
        {
            get { return SuitNetworkManager.Instance.Networks; }
        }

        internal SuitNetwork CreateNetwork(string name)
        {
            return SuitNetworkManager.Instance.Create(name);
        }

        internal void AssignNetwork(string networkId)
        {
            if (assignment != null)
                assignment.SetGroup(networkId);
        }

        internal void RenameNetwork(string networkId, string name)
        {
            SuitNetworkManager.Instance.Rename(networkId, name);
        }

        internal void DeleteNetwork(string networkId)
        {
            SuitNetworkManager.Instance.Delete(networkId);
        }

        internal void SetDefaultPermission(SuitPermission permission)
        {
            SuitNetwork network = AssignedNetwork;
            if (network != null)
                SetDefaultPermission(network.Id, permission);
        }

        internal void SetDefaultPermission(string networkId, SuitPermission permission)
        {
            SuitNetworkManager.Instance.SetDefaultPermission(networkId, permission);
        }

        internal SuitPermission? GetDuplicantPermission(string networkId, string duplicantId)
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(networkId);
            if (network != null && !string.IsNullOrEmpty(duplicantId) &&
                network.Overrides.TryGetValue(duplicantId, out SuitPermission permission))
                return permission;
            return null;
        }

        internal void SetDuplicantPermission(string networkId, string duplicantId, SuitPermission? permission)
        {
            SuitNetworkManager.Instance.SetOverride(networkId, duplicantId, permission);
        }

        internal SuitPermission? CycleDuplicantPermission(string networkId, string duplicantId)
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(networkId);
            if (network == null || string.IsNullOrEmpty(duplicantId))
                return null;

            SuitPermission? current = GetDuplicantPermission(networkId, duplicantId);
            SuitPermission oppositeDefault = network.DefaultPermission == SuitPermission.Allow
                ? SuitPermission.Disallow
                : SuitPermission.Allow;
            SuitPermission? next = !current.HasValue || current == network.DefaultPermission
                ? oppositeDefault
                : (SuitPermission?)null;
            SetDuplicantPermission(networkId, duplicantId, next);
            return next;
        }
    }
}
