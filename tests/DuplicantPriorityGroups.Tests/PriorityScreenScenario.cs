using DuplicantPriorityGroups;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class PriorityScreenScenario : IDisposable
{
    internal readonly PriorityGroupsData Data = new();
    internal readonly ChoreGroup Build = new() { Id = "Build", Name = "Building" };
    internal readonly ChoreGroup Clean = new() { Id = "Clean", Name = "Tidying" };
    internal readonly JobsTableScreen Screen;
    internal readonly PriorityGroupsScreen Owner;
    internal readonly Dictionary<string, TableColumn> Columns = new();
    // Placeholder widths for game-owned widgets.
    internal const float PortraitWidth = 48;
    internal const float NamesWidth = 128;
    internal const float PriorityWidth = 63;
    internal readonly PriorityGroup Builders;
    internal readonly TableRow DefaultRow;
    internal readonly TableRow HeaderRow;
    internal readonly RectTransform CanvasRect;
    internal readonly ScrollRect Scroll;
    // Skill from 0 to 1 per duplicant name and chore, which previews show as the game's cell tint.
    internal readonly Dictionary<(string Minion, string Chore), float> Skills = new();
    internal int PriorityLoads;
    internal int NameLoads;

    internal PriorityScreenScenario(params string[] extraChores)
    {
        Components.LiveMinionIdentities.Items.Clear();
        Components.MinionAssignablesProxy.Items.Clear();
        WorldExtensions.Worlds.Clear();
        DlcManager.Clustered = false;
        ClusterManager.Instance = new ClusterManager();
        Db.Get().ChoreGroups.resources.Clear();
        Db.Get().ChoreGroups.resources.AddRange(new[] { Build, Clean });
        List<ChoreGroup> extra = extraChores.Select(name => new ChoreGroup { Id = name, Name = name }).ToList();
        Db.Get().ChoreGroups.resources.InsertRange(1, extra);
        Immigration.Instance = new Immigration();
        SaveGame.Instance = new SaveGame();
        SaveGame.Instance.Attached[typeof(PriorityGroupsData)] = Data;
        PDialog.Root = new GameObject("Dialogs");
        PDialog.Active = null;
        Debug.Warnings.Clear();
        KMonoBehaviour.PlayedSounds.Clear();
        Time.unscaledTime = 0;
        Builders = Data.State.Create("Builders",
            new Dictionary<string, int> { ["Build"] = 5, ["Clean"] = 1 });
        Builders.Id = "Builders";
        var canvas = new GameObject("Canvas");
        canvas.AddComponent<Canvas>();
        CanvasRect = canvas.transform;
        CanvasRect.rect = new Rect(0, 0, 1920, 1080);
        var screen = new GameObject("Priorities");
        screen.transform.SetParent(canvas.transform, false);
        screen.AddComponent<VerticalLayoutGroup>();
        Screen = screen.AddComponent<JobsTableScreen>();
        var titleBar = new GameObject("TitleBar");
        titleBar.transform.SetParent(screen.transform, false);
        titleBar.transform.sizeDelta = new Vector2(600, 40);
        var close = new GameObject("CloseButton");
        close.transform.SetParent(titleBar.transform, false);
        close.transform.sizeDelta = new Vector2(30, 30);
        close.transform.localPosition = new Vector3(280, 0, 0);
        Screen.CloseButton = close.AddComponent<KButton>();
        var header = new GameObject("Header");
        header.transform.SetParent(screen.transform, false);
        header.transform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 56);
        Screen.header_content_transform = header.transform;
        var list = new GameObject("List");
        list.transform.SetParent(screen.transform, false);
        Scroll = list.AddComponent<ScrollRect>();
        Scroll.viewport = list.transform;
        Scroll.viewport.pivot = Vector2.zero;
        var contents = new GameObject("Contents");
        contents.transform.SetParent(list.transform, false);
        Scroll.content = contents.transform;
        Screen.scroll_content_transform = contents.transform;
        Columns.Add("Portrait", new PortraitColumn());
        Columns.Add("Names", new TableColumn((identity, widget) => NameLoads++));
        AddPriorityColumn(Build);
        foreach (ChoreGroup chore in extra)
            AddPriorityColumn(chore);
        AddPriorityColumn(Clean);
        Columns.Add("prioritize_row", new PrioritizeRowTableColumn(null,
            (_, _) => throw new InvalidOperationException("Group controls called the vanilla handler."),
            (_, _) => ""));
        Owner = screen.AddComponent<PriorityGroupsScreen>();
        Owner.Initialize(Screen, Columns);
        HeaderRow = AddRow(null, true);
        DefaultRow = AddRow(null);
    }

    private void AddPriorityColumn(ChoreGroup chore)
    {
        var column = new PrioritizationGroupTableColumn { userData = chore };
        column.on_load_action = (identity, widget) =>
        {
            PriorityLoads++;
            widget.GetComponent<TMP_Text>().text = identity is MinionIdentity minion
                ? minion.GetComponent<ChoreConsumer>().Priorities.GetValueOrDefault(chore.Id, 3).ToString()
                : Immigration.Instance.GetPersonalPriority(chore).ToString();
        };
        Columns.Add(chore.Id, column);
    }

    internal (TableRow Row, MinionIdentity Minion, MinionAssignablesProxy Proxy, ChoreConsumer Consumer)
        AddMember(int id, string name = "Duplicant")
    {
        var go = new GameObject(name);
        MinionIdentity minion = go.AddComponent<MinionIdentity>();
        minion.Name = name;
        minion.Owner = new Ownables();
        minion.Owner.Attached[typeof(KPrefabID)] = new KPrefabID { InstanceID = id };
        var proxy = new MinionAssignablesProxy { target = minion };
        proxy.Attached[typeof(KPrefabID)] = minion.Owner.GetComponent<KPrefabID>();
        minion.Owner.Attached[typeof(MinionAssignablesProxy)] = proxy;
        var consumer = new ChoreConsumer();
        minion.Attached[typeof(ChoreConsumer)] = consumer;
        Components.LiveMinionIdentities.Items.Add(minion);
        Components.MinionAssignablesProxy.Items.Add(proxy);
        TableRow row = AddRow(minion);
        return (row, minion, proxy, consumer);
    }

    private TableRow AddRow(MinionIdentity minion, bool header = false)
    {
        var go = new GameObject(minion?.Name ?? "NewDuplicants");
        go.AddComponent<HorizontalLayoutGroup>().spacing = 2;
        go.transform.SetParent(header ? Screen.header_content_transform : Screen.scroll_content_transform, false);
        TableRow row = go.AddComponent<TableRow>();
        row.Identity = minion;
        row.rowType = header ? TableRow.RowType.Header :
            minion == null ? TableRow.RowType.Default : TableRow.RowType.Minion;
        Screen.rows.Add(row);
        if (minion != null)
            Screen.all_sortable_rows.Add(row);
        foreach (KeyValuePair<string, TableColumn> entry in Columns)
        {
            TableColumn column = entry.Value;
            var widget = new GameObject(entry.Key);
            widget.AddComponent<TMP_Text>();
            LayoutElement size = widget.AddComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = entry.Key switch
            {
                "Portrait" => PortraitWidth,
                "Names" => NamesWidth,
                _ => PriorityWidth
            };
            // The game's name widget is a button that selects the duplicant.
            if (entry.Key == "Names")
                widget.AddComponent<KButton>();
            widget.transform.SetParent(go.transform, false);
            widget.transform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                widget.GetComponent<LayoutElement>().preferredWidth);
            column.widgets_by_row.Add(row, widget);
            column.on_load_action?.Invoke(minion, widget);
        }
        return row;
    }

    internal GameObject MemberDragArea(TableRow row) => Columns["Names"].widgets_by_row[row];

    internal void SetNativeColumnWidth(string column, float width)
    {
        foreach (GameObject widget in Columns[column].widgets_by_row.Values)
            widget.transform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
    }

    internal void SetNativeSpacing(float spacing)
    {
        foreach (TableRow row in Screen.rows)
            row.GetComponent<HorizontalLayoutGroup>().spacing = spacing;
    }

    // Default has one header per planet, keyed by the planet's world id.
    internal static string HeaderKey(string groupId, int world = 0) =>
        groupId == PriorityGroupState.DefaultId ? groupId + "@" + world : groupId;

    internal GameObject Header(string groupId, int world = 0) =>
        Screen.scroll_content_transform.Find("PriorityGroup_" + HeaderKey(groupId, world)).gameObject;

    internal static bool MoveShown(GameObject header) => Find(header, "MoveHere").activeSelf;

    // Turns on Spaced Out and adds a planet with its native divider row in the list.
    internal WorldContainer AddWorld(int id, string name)
    {
        DlcManager.Clustered = true;
        var go = new GameObject(name);
        WorldContainer world = go.AddComponent<WorldContainer>();
        world.id = id;
        world.Name = name;
        ClusterGridEntity entity = go.AddComponent<ClusterGridEntity>();
        entity.Name = name;
        entity.Icon = new Sprite { name = name };
        ClusterManager.Instance.Worlds.Add(world);
        var divider = new GameObject("WorldDivider_" + id);
        divider.transform.SetParent(Screen.scroll_content_transform, false);
        var nobody = new GameObject("NobodyRow");
        nobody.transform.SetParent(divider.transform, false);
        divider.AddComponent<HierarchyReferences>().References["NobodyRow"] = nobody.transform;
        Screen.worldDividers.Add(id, divider);
        return world;
    }

    internal static GameObject Find(GameObject root, string name) =>
        root.Descendants<Transform>().First(node => node.gameObject.name == name).gameObject;

    internal static void Click(GameObject root, string name) => Find(root, name).GetComponent<KButton>().Click();

    internal static void Lifecycle(object component, string method, params object[] arguments) =>
        component.GetType().GetMethod(method,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(component, arguments);

    public void Dispose()
    {
        Db.Get().ChoreGroups.resources.Clear();
        Components.LiveMinionIdentities.Items.Clear();
        Components.MinionAssignablesProxy.Items.Clear();
        WorldExtensions.Worlds.Clear();
        DlcManager.Clustered = false;
        ClusterManager.Instance = new ClusterManager();
        SaveGame.Instance = null;
        PDialog.Active = null;
    }
}

// Builds portraits the way the game's portrait column does, for the drag preview.
internal sealed class PortraitColumn : TableColumn
{
    public override GameObject GetMinionWidget(GameObject parent)
    {
        var portrait = new GameObject("Portrait");
        portrait.AddComponent<CrewPortrait>();
        portrait.transform.SetParent(parent.transform, false);
        return portrait;
    }
}
