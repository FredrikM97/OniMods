using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;

namespace DuplicantPriorityGroups
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class PriorityGroupsData : KMonoBehaviour, ISaveLoadable
    {
        [Serialize] private string savedGroups = "";
        private PriorityGroupState state;

        internal static PriorityGroupsData Instance => SaveGame.Instance == null
            ? null : SaveGame.Instance.GetComponent<PriorityGroupsData>();
        internal PriorityGroupState State => state ?? (state = PriorityGroupState.Deserialize(savedGroups));

        protected override void OnSpawn()
        {
            base.OnSpawn();
            _ = State;
            foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
                ApplyPending(minion);
        }

        [OnSerializing]
        private void OnSerialize()
        {
            if (state != null)
                savedGroups = state.Serialize();
        }

        internal static int MemberId(IAssignableIdentity identity)
        {
            // The assignables proxy survives storage, travel and restoration of the duplicant.
            return identity.GetSoleOwner().GetComponent<KPrefabID>().InstanceID;
        }

        internal Dictionary<string, int> Preset(PriorityGroup group)
        {
            var result = new Dictionary<string, int>();
            foreach (ChoreGroup chore in Db.Get().ChoreGroups.resources)
                if (chore.userPrioritizable)
                    result[chore.Id] = PriorityFor(group, chore);
            return result;
        }

        internal static int PriorityFor(PriorityGroup group, ChoreGroup chore)
        {
            return group.Id != PriorityGroupState.DefaultId &&
                group.Priorities.TryGetValue(chore.Id, out int priority)
                ? priority : Immigration.Instance.GetPersonalPriority(chore);
        }

        internal void Assign(IAssignableIdentity identity, string groupId)
        {
            PriorityGroup group = State.Get(groupId);
            int memberId = MemberId(identity);
            if (State.GroupFor(memberId) == groupId)
                return;
            // Default means "no group", so leaving a group keeps the current priorities.
            State.Assign(memberId, groupId, groupId == PriorityGroupState.DefaultId
                ? new Dictionary<string, int>() : Preset(group));
            ApplyPending(identity as MinionIdentity);
        }

        internal void SetPriority(string groupId, ChoreGroup chore, int priority)
        {
            PriorityGroupState.ValidatePriority(priority);
            PriorityGroup group = State.Get(groupId);
            if (groupId == PriorityGroupState.DefaultId)
                Immigration.Instance.SetPersonalPriority(chore, priority);
            else
                group.Priorities[chore.Id] = priority;
            foreach (MinionAssignablesProxy proxy in Components.MinionAssignablesProxy.Items)
            {
                int id = proxy.GetComponent<KPrefabID>().InstanceID;
                if (State.GroupFor(id) != groupId)
                    continue;
                State.QueuePriority(id, chore.Id, priority);
                ApplyPending(proxy.target as MinionIdentity);
            }
        }

        internal void ApplyPending(MinionIdentity minion)
        {
            if (minion == null || minion.GetSoleOwner() == null)
                return;
            if (!State.Members.TryGetValue(MemberId(minion), out PriorityGroupMember member) ||
                member.Pending.Count == 0)
                return;
            ChoreConsumer consumer = minion.GetComponent<ChoreConsumer>();
            if (consumer == null)
                throw new InvalidOperationException("Duplicant has no priority manager.");
            // Iterates the chore list, not Pending, so removing applied entries is safe.
            foreach (ChoreGroup chore in Db.Get().ChoreGroups.resources)
            {
                if (!member.Pending.TryGetValue(chore.Id, out int priority))
                    continue;
                if (!consumer.IsChoreGroupDisabled(chore))
                    consumer.SetPersonalPriority(chore, priority);
                member.Pending.Remove(chore.Id);
            }
        }
    }
}
