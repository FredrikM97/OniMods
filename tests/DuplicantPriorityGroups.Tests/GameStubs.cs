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
    internal static readonly List<string> PlayedSounds = new();
    public static void PlaySound(string sound) => PlayedSounds.Add(sound);
    protected virtual void OnSpawn() { }
    public void Spawn() => OnSpawn();
}
public class SaveGame : KMonoBehaviour
{
    public static SaveGame Instance;
    internal int ComponentLookups;

    public new T GetComponent<T>() where T : class
    {
        ComponentLookups++;
        return base.GetComponent<T>();
    }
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

public sealed class CrewPortrait : UnityEngine.MonoBehaviour
{
    public IAssignableIdentity Identity;
    public int Refreshes;
    public void SetIdentityObject(IAssignableIdentity identity, bool jobEnabled = true) => Identity = identity;
    public void ForceRefresh() => Refreshes++;
}
public sealed class TableRow : UnityEngine.MonoBehaviour
{
    public enum RowType { Header, Default, Minion, StoredMinon, WorldDivider }
    public RowType rowType;
    public IAssignableIdentity Identity;
    public KButton selectMinionButton;
    public IAssignableIdentity GetIdentity() => Identity;
}
public class TableScreen : UnityEngine.MonoBehaviour
{
    public UnityEngine.GameObject prefab_row_empty = new("RowPrefab");
    public readonly Dictionary<int, UnityEngine.GameObject> worldDividers = new();
    public readonly List<TableRow> rows = new();
    public readonly List<TableRow> all_sortable_rows = new();
    public UnityEngine.Transform header_content_transform;
    public KButton CloseButton;
    public UnityEngine.Transform scroll_content_transform;
}
public sealed class JobsTableScreen : TableScreen
{
    public struct PriorityInfo
    {
        public string name;
        public int priority;
        public UnityEngine.Sprite sprite;
    }
    // The sprite names JobsTableScreen loads for priorities 0 to 5.
    private static readonly string[] PrioritySprites =
    {
        "icon_priority_disabled", "icon_priority_down_2", "icon_priority_down",
        "icon_priority_flat", "icon_priority_up", "icon_priority_up_2"
    };
    public static readonly List<PriorityInfo> priorityInfo =
        Enumerable.Range(0, 6).Select(priority => new PriorityInfo
        {
            name = priority.ToString(),
            priority = priority,
            sprite = new UnityEngine.Sprite { name = PrioritySprites[priority] }
        }).ToList();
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
public sealed class PrioritizationGroupTableColumn : TableColumn
{
    public object userData;
    public override UnityEngine.GameObject GetDefaultWidget(UnityEngine.GameObject parent)
    {
        var go = new UnityEngine.GameObject("Priority");
        go.transform.SetParent(parent.transform, false);
        go.AddComponent<OptionSelector>();
        go.AddComponent<ToolTip>();
        go.AddComponent<TMPro.TMP_Text>();
        PrefabWidth(go);
        return go;
    }

    // Matches the fixed width of the other placeholder widgets in PriorityScreenScenario.
    internal static void PrefabWidth(UnityEngine.GameObject go)
    {
        UnityEngine.UI.LayoutElement size = go.AddComponent<UnityEngine.UI.LayoutElement>();
        size.minWidth = size.preferredWidth = 63;
    }
}
public sealed class PrioritizeRowTableColumn : TableColumn
{
    private readonly Action<object, int> change;
    private readonly Func<object, int, string> hover;
    public PrioritizeRowTableColumn(object data, Action<object, int> change, Func<object, int, string> hover)
    {
        this.change = change;
        this.hover = hover;
    }
    public override UnityEngine.GameObject GetDefaultWidget(UnityEngine.GameObject parent)
    {
        var go = new UnityEngine.GameObject("RowControls");
        go.transform.SetParent(parent.transform, false);
        PrioritizationGroupTableColumn.PrefabWidth(go);
        foreach (int delta in new[] { -1, 1 })
        {
            var button = new UnityEngine.GameObject(delta > 0 ? "UpButton" : "DownButton");
            button.transform.SetParent(go.transform, false);
            button.AddComponent<KButton>().onClick = () => change(go, delta);
            button.AddComponent<ToolTip>().OnToolTip = () => hover(go, delta);
        }
        return go;
    }
}
public sealed class OptionSelector : UnityEngine.Component
{
    public sealed class DisplayOptionInfo
    {
        public IList<UnityEngine.Sprite> fgOptions;
        public int fgIndex;
        public UnityEngine.Color32 fillColour;
    }
    public System.Action<object, int> OnChangePriority;
    public DisplayOptionInfo Display;
    public void ConfigureItem(bool disabled, DisplayOptionInfo info) => Display = info;
}
public sealed class GlobalAssets
{
    public static readonly GlobalAssets Instance = new();
    public static string GetSound(string name, bool force_no_warning = false) => name;
    public readonly ColorSet colorSet = new();
    public sealed class ColorSet
    {
        public UnityEngine.Color32 PrioritiesNeutralColor;
    }
}
public static class Util
{
    public static UnityEngine.GameObject KInstantiateUI(UnityEngine.GameObject prefab,
        UnityEngine.GameObject parent, bool force_active)
    {
        var go = new UnityEngine.GameObject(prefab.name);
        go.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        // The native row background is a framed, lighter KImage.
        KImage background = go.AddComponent<KImage>();
        background.sprite = new UnityEngine.Sprite { name = "row_frame" };
        background.color = new UnityEngine.Color(0.8f, 0.8f, 0.85f, 1);
        var select = new UnityEngine.GameObject("SelectMinion");
        select.transform.SetParent(go.transform, false);
        select.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
        go.AddComponent<TableRow>().selectMinionButton = select.AddComponent<KButton>();
        go.transform.SetParent(parent.transform, false);
        return go;
    }
}
public sealed class ToolTip : UnityEngine.Component
{
    public string Text;
    public System.Func<string> OnToolTip;
    public void SetSimpleTooltip(string text) => Text = text;
}
public sealed class KButton : UnityEngine.Component
{
    public UnityEngine.UI.Image fgImage;
    public System.Action onClick;
    public System.Action onDoubleClick;
    public void Click() => onClick?.Invoke();
    public void DoubleClick() => onDoubleClick?.Invoke();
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
    public int id;
    public bool IsDiscovered = true;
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

public static class DlcManager
{
    public static bool Clustered;
    public static bool FeatureClusterSpaceEnabled() => Clustered;
}
public sealed class ClusterManager
{
    public static ClusterManager Instance = new();
    public int activeWorldId;
    public readonly List<WorldContainer> Worlds = new();
    public List<int> GetWorldIDsSorted() => Worlds.Select(world => world.id).ToList();
    public WorldContainer GetWorld(int id) => Worlds.Find(world => world.id == id);
}
public sealed class HierarchyReferences : UnityEngine.Component
{
    public readonly Dictionary<string, UnityEngine.Component> References = new();
    public bool HasReference(string name) => References.ContainsKey(name);
    public UnityEngine.Component GetReference(string name) => References[name];
}
