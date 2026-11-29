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
        public void DockCanOnlyUseNetworksFromItsSuitType()
        {
            SuitNetwork atmo = SuitNetworkManager.Instance.Create("Atmo", "Atmo One");
            SuitNetwork jet = SuitNetworkManager.Instance.Create("Jet", "Jet One");
            var atmoDock = new SuitDockAssignment();
            var jetDock = new SuitDockAssignment();

            atmoDock.SetGroup(atmo.Id);
            jetDock.SetSuitType("Jet");
            jetDock.SetGroup(jet.Id);

            Assert.Equal(atmo.Id, atmoDock.GroupId);
            Assert.Equal(jet.Id, jetDock.GroupId);

            atmoDock.SetGroup(jet.Id);
            Assert.Equal(atmo.Id, atmoDock.GroupId);
            jetDock.SetGroup(atmo.Id);
            Assert.Equal(jet.Id, jetDock.GroupId);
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
