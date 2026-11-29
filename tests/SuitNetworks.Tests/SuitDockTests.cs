namespace SuitNetworks
{
    public sealed class SuitDockTests : IDisposable
    {
        public SuitDockTests() => SuitNetworkManager.Clear();
        public void Dispose() => SuitNetworkManager.Clear();

        [Fact]
        public void DockAssignmentDefaultsToUnassignedAtmoAndCleansInvalidReferences()
        {
            var assignment = new SuitDockAssignment();
            Assert.Equal("Atmo", assignment.SuitType);
            Assert.Null(assignment.GroupId);

            assignment.SetSuitType("Jet");
            Assert.Equal("Jet", assignment.SuitType);

            assignment.SetSuitType("Lead");
            Assert.Equal("Jet", assignment.SuitType);
        }

        [Fact]
        public void DocksOfDifferentSuitTypesCanUseTheSameGroup()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Shared Group");
            var atmoDock = new SuitDockAssignment();
            var jetDock = new SuitDockAssignment();

            atmoDock.SetGroup(network.Id);
            jetDock.SetSuitType("Jet");
            jetDock.SetGroup(network.Id);

            Assert.Equal(network.Id, atmoDock.GroupId);
            Assert.Equal(network.Id, jetDock.GroupId);
        }

        [Fact]
        public void AssociationTracksNetworkAndSuitTypeUntilCleared()
        {
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Jet", "network-a");

            Assert.True(association.IsWearingSuit);
            Assert.Equal("Jet", association.SuitType);
            Assert.Equal("network-a", association.NetworkId);

            association.Clear();
            Assert.False(association.IsWearingSuit);
            Assert.Null(association.SuitType);
            Assert.Null(association.NetworkId);
        }

        [Fact]
        public void AssociationNormalizesMissingSuitTypeAndNetwork()
        {
            var association = new SuitNetworkAssociation();
            association.SetNetwork("", "");

            Assert.Equal("Atmo", association.SuitType);
            Assert.Null(association.NetworkId);
        }
    }
}
