using NoMoreDispenserLoops;
using UnityEngine;

public sealed class ConveyorLoopTests : RegistryTest
{
    [Fact]
    public void OnlyEnabledLoadersReturningToProtectedTileAreBlocked()
    {
        var scenario = new FetchScenario();
        var loader = Loader(5);
        var network = Connect(5);
        var chute = Chute(30);
        network.sinks.Add(Sink(chute, 30));
        Grid.Solid[30] = Grid.Solid[20] = Grid.Solid[10] = false;

        Assert.False(DispenserFetchFilter.IsExcluded(scenario.DropPile, loader));
        DispenserOptions.PreventConveyorLoops = true;
        Assert.True(DispenserFetchFilter.IsExcluded(scenario.DropPile, loader));
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.DropPile, scenario.Bin));
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.Alternate, loader));
        Assert.False(DispenserFetchFilter.IsExcluded(new Pickupable { cachedCell = 10, storage = scenario.Bin }, loader));

        Grid.Solid[20] = true;
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.DropPile, loader));
    }

    [Fact]
    public void FollowsBridgesAndTheMatchingFilterOutput()
    {
        var scenario = new FetchScenario();
        var loader = Loader(5);
        var first = Connect(5);
        var bridgeOutput = Connect(7);
        var matchingOutput = Connect(9);
        var bridge = Endpoint(6, 7);
        bridge.Components[typeof(SolidConduitBridge)] = new SolidConduitBridge();
        first.sinks.Add(Sink(bridge, 6));
        var filter = Endpoint(8, 11);
        filter.Components[typeof(ElementFilter)] = new ElementFilter { FilteredCell = 9 };
        filter.Components[typeof(Filterable)] = new Filterable { SelectedTag = 4 };
        bridgeOutput.sinks.Add(Sink(filter, 8));
        matchingOutput.sinks.Add(Sink(Chute(10), 10));
        scenario.DropPile.KPrefabID.PrefabTag = 4;
        DispenserOptions.PreventConveyorLoops = true;

        Assert.True(DispenserFetchFilter.IsExcluded(scenario.DropPile, loader));
        scenario.DropPile.KPrefabID.PrefabTag = 3;
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.DropPile, loader));
    }

    [Fact]
    public void LoaderTargetAndBatchedDeliveriesRespectLoopProtection()
    {
        var scenario = new FetchScenario();
        var loader = Loader(5);
        Connect(5).sinks.Add(Sink(Chute(10), 10));
        DispenserOptions.PreventConveyorLoops = true;
        var loaderChore = new FetchChore { destination = loader };
        var binChore = new FetchChore { destination = scenario.Bin };
        Game.Instance.fetchManager = scenario.Manager;
        Pickupable result = null;

        Assert.False(DispenserFindFetchTargetPatch.Prefix(loaderChore, Duplicant(), ref result));
        Assert.Same(scenario.Alternate, result);
        var contexts = new List<Chore.Precondition.Context>
        {
            new() { chore = loaderChore }, new() { chore = binChore }
        };
        var context = new Chore.Precondition.Context { data = scenario.Alternate };
        DispenserFetchAreaScopePatch.Prefix(binChore, context, out var previous);
        SeparateDispenserDeliveriesPatch.Postfix(binChore, context, contexts);
        DispenserFetchAreaPickupPatch.FilterDeliveries(scenario.DropPile);
        Assert.Same(binChore, Assert.Single(contexts).chore);
        DispenserFetchAreaScopePatch.Finalizer(null, previous);
    }

    private static Storage Loader(int output)
    {
        var go = Endpoint(0, output);
        go.Components[typeof(SolidConduitInbox)] = new SolidConduitInbox();
        return go.Storage;
    }

    private static GameObject Endpoint(int input, int output)
    {
        var go = new GameObject();
        go.Storage = new Storage { gameObject = go };
        go.Components[typeof(Building)] = new Building { Input = input, Output = output };
        return go;
    }

    private static GameObject Chute(int cell)
    {
        var go = Endpoint(cell, 0);
        go.transform.position = new Vector3 { Cell = cell };
        go.Components[typeof(SolidConduitDropper)] = new SolidConduitDropper();
        return go;
    }

    private static FlowUtilityNetwork Connect(int cell)
    {
        var network = new FlowUtilityNetwork();
        ((TestConveyorNetworks)Game.Instance.solidConduitFlow.networkMgr).Networks[cell] = network;
        return network;
    }

    private static FlowUtilityNetwork.Item Sink(GameObject go, int cell) =>
        new() { GameObject = go, Cell = cell };
}
