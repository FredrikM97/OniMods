using System;
using System.Collections.Generic;
using UnityEngine;

namespace SuitNetworks
{
    public enum SuitPermission
    {
        Allow,
        Disallow
    }

    public static class SuitNetworkRules
    {
        public static string GetSuitType(SuitLocker locker)
        {
            if (locker == null)
                return "Atmo";
            return GetSuitType(locker.gameObject);
        }

        public static string GetSuitType(GameObject gameObject)
        {
            if (gameObject == null)
                return "Atmo";
            if (gameObject.GetComponent<JetSuitLocker>() != null)
                return "Jet";
            if (gameObject.GetComponent<LeadSuitLocker>() != null)
                return "Lead";
            return "Atmo";
        }

        public static string NormalizeSuitType(string suitType)
        {
            return string.IsNullOrEmpty(suitType) ? "Atmo" : suitType;
        }

        public static string GetDuplicantId(int persistentInstanceId)
        {
            return persistentInstanceId < 0 ? null : persistentInstanceId.ToString();
        }

        public static string NetworkKey(string suitType, string networkId)
        {
            return (string.IsNullOrEmpty(suitType) ? "Atmo" : suitType) + ":" + (networkId ?? "");
        }
        public static string NormalizeNetwork(string groupId)
        {
            return string.IsNullOrEmpty(groupId) ? null : groupId;
        }

        public static bool NetworksMatch(string source, string destination)
        {
            return string.Equals(NormalizeNetwork(source), NormalizeNetwork(destination), StringComparison.Ordinal);
        }

        internal static bool RequiresReturnVacancy(bool checkpointRequiresVacancy)
        {
            return checkpointRequiresVacancy || !SuitNetworksOptions.AllowGroupedSuitDrops;
        }

        internal static bool HasAssignedDock(IList<SuitLocker> lockers)
        {
            foreach (SuitLocker locker in lockers)
            {
                SuitDockAssignment assignment = locker == null ? null : locker.GetComponent<SuitDockAssignment>();
                if (assignment != null && assignment.Network != null)
                    return true;
            }
            return false;
        }

        internal static bool HasUnassignedDock(IList<SuitLocker> lockers)
        {
            foreach (SuitLocker locker in lockers)
            {
                if (locker == null)
                    continue;
                SuitDockAssignment assignment = locker.GetComponent<SuitDockAssignment>();
                if (assignment == null || assignment.Network == null)
                    return true;
            }
            return false;
        }

        internal static bool CanReturnToDock(SuitNetworkAssociation association, SuitLocker locker)
        {
            return association == null ||
                (association.CanReturnTo(locker.GetComponent<SuitDockAssignment>()) &&
                    (!association.RequiresMatchingDock || locker.CanDropOffSuit()));
        }

        internal static SuitLocker FindPickupLocker(IList<SuitLocker> lockers, int duplicantInstanceId,
            int pickupCell, IList<PathFinder.Path.Node> path)
        {
            string duplicantId = GetDuplicantId(duplicantInstanceId);
            SuitLocker selected = null;
            float selectedScore = -1f;
            bool selectedGrouped = false;
            foreach (SuitLocker locker in lockers)
            {
                if (locker == null || locker.GetPartiallyChargedOutfit() == null)
                    continue;
                SuitDockAssignment assignment = locker.GetComponent<SuitDockAssignment>();
                SuitNetwork network = assignment == null ? null : assignment.Network;
                string suitType = assignment == null ? GetSuitType(locker) : assignment.SuitType;
                if ((network != null && !network.IsAllowed(duplicantId)) ||
                    !SuitNetworkNavigation.CanCompleteRoute(suitType, network == null ? null : network.Id,
                        pickupCell, path))
                    continue;

                bool grouped = network != null;
                float score = locker.GetSuitScore();
                if (selected == null || (grouped && !selectedGrouped) ||
                    (grouped == selectedGrouped && score > selectedScore))
                {
                    selected = locker;
                    selectedScore = score;
                    selectedGrouped = grouped;
                }
            }
            return selected;
        }

        internal static SuitLocker FindReturnLocker(IList<SuitLocker> lockers,
            SuitNetworkAssociation association, bool requireVacancy = true)
        {
            foreach (SuitLocker locker in lockers)
            {
                if (locker != null && (!requireVacancy || locker.CanDropOffSuit()) &&
                    (association == null || association.CanReturnTo(locker.GetComponent<SuitDockAssignment>())))
                    return locker;
            }
            return null;
        }

        public static bool IsAllowed(SuitPermission defaultPermission, SuitPermission? overridePermission)
        {
            SuitPermission effective = overridePermission ?? defaultPermission;
            return effective == SuitPermission.Allow;
        }
    }
}
