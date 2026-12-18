using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace DuplicantPriorityGroups
{
    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PriorityGroup
    {
        [JsonProperty] internal string Id;
        [JsonProperty] internal string Name;
        [JsonProperty] internal bool Collapsed;
        // The planet or rocket the group belongs to. Older saves have none until the screen places them.
        [JsonProperty] internal int WorldId = PriorityGroupState.NoWorld;
        [JsonProperty] internal Dictionary<string, int> Priorities = new Dictionary<string, int>();
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PriorityGroupMember
    {
        [JsonProperty] internal string GroupId = PriorityGroupState.DefaultId;
        [JsonProperty] internal Dictionary<string, int> Pending = new Dictionary<string, int>();
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PriorityGroupState
    {
        internal const string DefaultId = "default";
        internal const int NoWorld = -1;
        internal const int MaxNameLength = 40;
        internal const int MinPriority = 0;
        internal const int MaxPriority = 5;
        [JsonProperty]
        internal List<PriorityGroup> Groups = new List<PriorityGroup>
        {
            new PriorityGroup { Id = DefaultId, Name = "Default" }
        };
        [JsonProperty]
        internal Dictionary<int, PriorityGroupMember> Members =
            new Dictionary<int, PriorityGroupMember>();
        // Default is shown once per planet, so each planet remembers whether its Default list is collapsed.
        [JsonProperty]
        internal HashSet<int> CollapsedDefaults = new HashSet<int>();

        internal PriorityGroup Get(string id)
        {
            return Groups.Find(group => group.Id == id) ??
                throw new InvalidOperationException("Priority group does not exist: " + id);
        }

        // Default always comes first on screen; the saved order is left unchanged.
        internal List<PriorityGroup> DisplayOrder()
        {
            var groups = new List<PriorityGroup>(Groups.Count);
            CopyDisplayOrder(groups);
            return groups;
        }

        internal void CopyDisplayOrder(List<PriorityGroup> destination)
        {
            destination.Clear();
            destination.Add(Get(DefaultId));
            foreach (PriorityGroup group in Groups)
                if (group.Id != DefaultId)
                    destination.Add(group);
        }

        internal string GroupFor(int memberId)
        {
            return Members.TryGetValue(memberId, out PriorityGroupMember member)
                ? member.GroupId : DefaultId;
        }

        internal PriorityGroup Create(string name, IDictionary<string, int> priorities, int worldId = NoWorld)
        {
            ValidateName(name, null, worldId);
            var group = new PriorityGroup
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name.Trim(),
                WorldId = worldId,
                Priorities = new Dictionary<string, int>(priorities)
            };
            Groups.Add(group);
            return group;
        }

        internal void Rename(string id, string name)
        {
            PriorityGroup group = Get(id);
            ValidateName(name, id, group.WorldId);
            group.Name = name.Trim();
        }

        internal void ValidateName(string name, string exceptId, int worldId)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength ||
                name.IndexOfAny(new[] { '<', '>', '\n', '\r' }) >= 0)
                throw new ArgumentException("Use a group name of 1-" + MaxNameLength +
                    " characters without markup or line breaks.");
            // Default appears on every planet, so its name must differ from every group.
            bool everywhere = exceptId == DefaultId;
            if (Groups.Exists(group => group.Id != exceptId &&
                (everywhere || group.Id == DefaultId || group.WorldId == worldId) &&
                string.Equals(group.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("A group with that name already exists.");
        }

        internal void Assign(int memberId, string groupId, IDictionary<string, int> preset)
        {
            Get(groupId);
            Members[memberId] = new PriorityGroupMember
            {
                GroupId = groupId,
                Pending = new Dictionary<string, int>(preset)
            };
        }

        // Gives groups from older saves a home planet.
        internal void PlaceUnplaced(int worldId)
        {
            foreach (PriorityGroup group in Groups)
                if (group.Id != DefaultId && group.WorldId == NoWorld)
                    group.WorldId = worldId;
        }

        internal void QueuePriority(int memberId, string choreId, int priority)
        {
            ValidatePriority(priority);
            if (!Members.TryGetValue(memberId, out PriorityGroupMember member))
            {
                member = new PriorityGroupMember();
                Members.Add(memberId, member);
            }
            member.Pending[choreId] = priority;
        }

        internal void Delete(string id)
        {
            if (id == DefaultId)
                throw new InvalidOperationException("The default group cannot be deleted.");
            Groups.Remove(Get(id));
            foreach (PriorityGroupMember member in Members.Values)
            {
                if (member.GroupId != id)
                    continue;
                member.GroupId = DefaultId;
                member.Pending.Clear();
            }
        }

        internal static void ValidatePriority(int priority)
        {
            if (priority < MinPriority || priority > MaxPriority)
                throw new ArgumentOutOfRangeException(nameof(priority));
        }

        internal string Serialize()
        {
            return JsonConvert.SerializeObject(this);
        }

        internal static PriorityGroupState Deserialize(string json)
        {
            if (string.IsNullOrEmpty(json))
                return new PriorityGroupState();
            var state = JsonConvert.DeserializeObject<PriorityGroupState>(json,
                new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace });
            if (state != null && state.CollapsedDefaults == null)
                state.CollapsedDefaults = new HashSet<int>();
            if (state == null || state.Groups == null || state.Members == null ||
                state.Groups.Count == 0)
                throw new InvalidOperationException("Invalid saved priority groups.");
            var ids = new HashSet<string>();
            foreach (PriorityGroup group in state.Groups)
            {
                if (group == null || string.IsNullOrEmpty(group.Id) || !ids.Add(group.Id) ||
                    group.Priorities == null)
                    throw new InvalidOperationException("Invalid saved priority group.");
                foreach (int priority in group.Priorities.Values)
                    ValidatePriority(priority);
            }
            foreach (PriorityGroup group in state.Groups)
                state.ValidateName(group.Name, group.Id, group.WorldId);
            state.Get(DefaultId);
            foreach (PriorityGroupMember member in state.Members.Values)
            {
                if (member == null || member.Pending == null)
                    throw new InvalidOperationException("Invalid saved priority group member.");
                state.Get(member.GroupId);
                foreach (int priority in member.Pending.Values)
                    ValidatePriority(priority);
            }
            return state;
        }
    }
}
