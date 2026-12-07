using System.Collections.Generic;
using NoMoreDispenserLoops;
using UnityEngine;

internal static class ConveyorLoopFilter
{
    internal static bool IsLoader(Storage storage)
    {
        return DispenserOptions.PreventConveyorLoops && storage != null &&
            storage.GetComponent<SolidConduitInbox>() != null;
    }

    internal static bool IsExcluded(Pickupable pickup, Storage destination)
    {
        if (!IsLoader(destination) || pickup.storage != null ||
            !DropTileRegistry.IsCellExcluded(pickup.cachedCell))
            return false;

        Building loader = destination.GetComponent<Building>();
        IUtilityNetworkMgr networks = Game.Instance.solidConduitFlow.networkMgr;
        var first = networks.GetNetworkForCell(loader.GetUtilityOutputCell()) as FlowUtilityNetwork;
        if (first == null)
            return false;

        var visited = new HashSet<FlowUtilityNetwork> { first };
        var pending = new Queue<FlowUtilityNetwork>();
        pending.Enqueue(first);
        while (pending.Count != 0)
        {
            FlowUtilityNetwork network = pending.Dequeue();
            foreach (FlowUtilityNetwork.IItem sink in network.sinks)
            {
                GameObject endpoint = sink.GameObject;
                if (endpoint == null)
                    continue;

                SolidConduitDropper chute = endpoint.GetComponent<SolidConduitDropper>();
                if (chute != null)
                {
                    Storage storage = endpoint.GetComponent<Storage>();
                    int dropCell = Grid.PosToCell(storage.transform.position + (Vector3)storage.dropOffset);
                    int bottomCell;
                    if (NoMoreDispenserLoopsComponent.FindLandingCell(dropCell, out bottomCell) == pickup.cachedCell)
                        return true;
                }

                Building building = endpoint.GetComponent<Building>();
                if (building == null || sink.Cell != building.GetUtilityInputCell())
                    continue;
                if (endpoint.GetComponent<SolidConduitBridge>() != null)
                    EnqueueNetwork(networks, building.GetUtilityOutputCell(), visited, pending);
                else
                {
                    ElementFilter filter = endpoint.GetComponent<ElementFilter>();
                    if (filter != null && filter.HasSecondaryConduitType(ConduitType.Solid))
                    {
                        Filterable selected = endpoint.GetComponent<Filterable>();
                        int output = selected.SelectedTag == pickup.KPrefabID.PrefabTag
                            ? filter.GetFilteredCell() : building.GetUtilityOutputCell();
                        EnqueueNetwork(networks, output, visited, pending);
                    }
                }
            }
        }
        return false;
    }

    private static void EnqueueNetwork(IUtilityNetworkMgr networks, int cell,
        HashSet<FlowUtilityNetwork> visited, Queue<FlowUtilityNetwork> pending)
    {
        var network = networks.GetNetworkForCell(cell) as FlowUtilityNetwork;
        if (network != null && visited.Add(network))
            pending.Enqueue(network);
    }
}
