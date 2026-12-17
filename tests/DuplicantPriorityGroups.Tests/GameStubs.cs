using System;
using System.Collections.Generic;

namespace KSerialization
{
    public enum MemberSerialization { OptIn }
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class SerializationConfigAttribute : Attribute
    {
        public SerializationConfigAttribute(MemberSerialization serialization) { }
    }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeAttribute : Attribute { }
}

public interface ISaveLoadable { }
public class KMonoBehaviour : UnityEngine.MonoBehaviour
{
    protected virtual void OnSpawn() { }
    public void Spawn() => OnSpawn();
}
public class SaveGame : KMonoBehaviour
{
    public static SaveGame Instance;
}
public interface IAssignableIdentity
{
    Ownables GetSoleOwner();
    string GetProperName();
}
public class Ownables : KMonoBehaviour { }
public class KPrefabID { public int InstanceID; }
public class MinionIdentity : KMonoBehaviour, IAssignableIdentity
{
    public Ownables Owner;
    public string Name = "Duplicant";
    public Ownables GetSoleOwner() => Owner;
    public string GetProperName() => Name;
}
public class MinionAssignablesProxy : KMonoBehaviour
{
    public IAssignableIdentity target;
    public UnityEngine.GameObject GetTargetGameObject() => (target as UnityEngine.Component)?.gameObject;
}
public static class Components
{
    public static readonly ComponentList<MinionIdentity> LiveMinionIdentities = new();
    public static readonly ComponentList<MinionAssignablesProxy> MinionAssignablesProxy = new();
}
public class ComponentList<T>
{
    public readonly List<T> Items = new();
}
public class ChoreGroup
{
    public string Id;
    public string Name;
    public bool userPrioritizable = true;
}
public class ChoreGroups
{
    public readonly List<ChoreGroup> resources = new();
}
public class Db
{
    private static readonly Db instance = new();
    public static Db Get() => instance;
    public readonly ChoreGroups ChoreGroups = new();
}
public class ChoreConsumer
{
    public readonly Dictionary<string, int> Priorities = new();
    public readonly HashSet<string> Disabled = new();
    public bool IsChoreGroupDisabled(ChoreGroup chore) => Disabled.Contains(chore.Id);
    public System.Action BeforeSet;
    public void SetPersonalPriority(ChoreGroup chore, int value)
    {
        BeforeSet?.Invoke();
        Priorities[chore.Id] = value;
    }
}
public class Immigration
{
    public static Immigration Instance = new();
    public readonly Dictionary<string, int> Priorities = new();
    public void SetPersonalPriority(ChoreGroup chore, int value) => Priorities[chore.Id] = value;
    public int GetPersonalPriority(ChoreGroup chore) => Priorities.TryGetValue(chore.Id, out int value) ? value : 3;
}

public sealed class TableRow : UnityEngine.MonoBehaviour
{
    public enum RowType { Header, Default, Minion, StoredMinon, WorldDivider }
    public RowType rowType;
    public IAssignableIdentity Identity;
    public IAssignableIdentity GetIdentity() => Identity;
}
public class TableScreen : UnityEngine.MonoBehaviour
{
    public readonly Dictionary<int, UnityEngine.GameObject> worldDividers = new();
    public readonly List<TableRow> rows = new();
    public readonly List<TableRow> all_sortable_rows = new();
    public UnityEngine.Transform header_content_transform;
    public UnityEngine.Transform scroll_content_transform;
}
public sealed class JobsTableScreen : TableScreen
{
    public struct PriorityInfo
    {
        public string name;
    }
    public static readonly List<PriorityInfo> priorityInfo =
        Enumerable.Range(0, 6).Select(priority => new PriorityInfo { name = priority.ToString() }).ToList();
    public bool Visible = true;
    public bool IsScreenActive() => Visible;
}

public class TableColumn
{
    public TableScreen screen;
    public System.Action<IAssignableIdentity, UnityEngine.GameObject> on_load_action;
    public readonly Dictionary<TableRow, UnityEngine.GameObject> widgets_by_row = new();
    public TableColumn(System.Action<IAssignableIdentity, UnityEngine.GameObject> load = null, object sort = null) =>
        on_load_action = load;
    public virtual UnityEngine.GameObject GetHeaderWidget(UnityEngine.GameObject parent) => null;
    public virtual UnityEngine.GameObject GetDefaultWidget(UnityEngine.GameObject parent) => null;
    public virtual UnityEngine.GameObject GetMinionWidget(UnityEngine.GameObject parent) => null;
}
public sealed class PrioritizationGroupTableColumn : TableColumn { }
public sealed class ToolTip : UnityEngine.Component
{
    public string Text;
    public void SetSimpleTooltip(string text) => Text = text;
}
public sealed class KButton : UnityEngine.Component
{
    public UnityEngine.UI.Image fgImage;
    public System.Action onClick;
    public void Click() => onClick?.Invoke();
}
public sealed class KScreen : UnityEngine.Component
{
    public System.Action Closed;
    public void Deactivate()
    {
        Closed?.Invoke();
        UnityEngine.Object.Destroy(gameObject);
    }
}
public sealed class WorldContainer : UnityEngine.Component
{
    public string Name;
    public string GetProperName() => Name;
}
public sealed class ClusterGridEntity : UnityEngine.Component
{
    public string Name;
    public UnityEngine.Sprite Icon;
    public UnityEngine.Sprite GetUISprite() => Icon;
}
public static class WorldExtensions
{
    public static readonly Dictionary<UnityEngine.GameObject, WorldContainer> Worlds = new();
    public static WorldContainer GetMyWorld(this UnityEngine.GameObject go) =>
        Worlds.GetValueOrDefault(go);
}
