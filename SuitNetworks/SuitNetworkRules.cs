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
