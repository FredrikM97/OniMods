namespace SuitNetworks
{
    public sealed class SuitNetworkTests : IDisposable
    {
        public SuitNetworkTests()
        {
            SuitNetworkManager.Clear();
        }

        public void Dispose()
        {
            SuitNetworkManager.Clear();
        }

        [Theory]
        [InlineData(SuitPermission.Allow, null, true)]
        [InlineData(SuitPermission.Allow, SuitPermission.Allow, true)]
        [InlineData(SuitPermission.Allow, SuitPermission.Disallow, false)]
        [InlineData(SuitPermission.Disallow, null, false)]
        [InlineData(SuitPermission.Disallow, SuitPermission.Allow, true)]
        [InlineData(SuitPermission.Disallow, SuitPermission.Disallow, false)]
        public void PermissionEvaluationUsesOverridesOverTheDefault(
            SuitPermission defaultPermission,
            SuitPermission? overridePermission,
            bool expected)
        {
            Assert.Equal(expected, SuitNetworkRules.IsAllowed(defaultPermission, overridePermission));
        }

        [Fact]
        public void NetworkMatchingSeparatesSuitTypesAndNetworkIds()
        {
            Assert.True(SuitNetworkRules.NetworksMatch("Jet:network-a", "Jet:network-a"));
            Assert.False(SuitNetworkRules.NetworksMatch("Jet:network-a", "Jet:network-b"));
            Assert.False(SuitNetworkRules.NetworksMatch("Jet:network-a", "Atmo:network-a"));
            Assert.Equal("Jet:alpha", SuitNetworkRules.NetworkKey("Jet", "alpha"));
            Assert.Equal("Atmo:alpha", SuitNetworkRules.NetworkKey("", "alpha"));
        }

        [Fact]
        public void DuplicantPermissionsUseThePersistentPrefabId()
        {
            Assert.Equal("42", SuitNetworkRules.GetDuplicantId(42));
            Assert.Null(SuitNetworkRules.GetDuplicantId(-1));
        }

        [Fact]
        public void NormalizeTreatsEmptySuitTypeAndNetworkAsAtmoAndUnassigned()
        {
            Assert.Equal("Atmo", SuitNetworkRules.NormalizeSuitType(""));
            Assert.Equal("Atmo", SuitNetworkRules.NormalizeSuitType(null));
            Assert.Null(SuitNetworkRules.NormalizeNetwork(""));
            Assert.Null(SuitNetworkRules.NormalizeNetwork(null));
            Assert.Equal("network-a", SuitNetworkRules.NormalizeNetwork("network-a"));
        }

        [Fact]
        public void SuitTypeDetectionUsesTheActualDockComponent()
        {
            var atmo = new UnityEngine.GameObject();
            var jet = new UnityEngine.GameObject();
            jet.SetComponent(new JetSuitLocker());
            var lead = new UnityEngine.GameObject();
            lead.SetComponent(new LeadSuitLocker());

            Assert.Equal("Atmo", SuitNetworkRules.GetSuitType(atmo));
            Assert.Equal("Jet", SuitNetworkRules.GetSuitType(jet));
            Assert.Equal("Lead", SuitNetworkRules.GetSuitType(lead));
            Assert.Equal("Atmo", SuitNetworkRules.GetSuitType((SuitLocker)null));
        }

        [Fact]
        public void AGroupCanBeAssignedToDocksOfDifferentSuitTypes()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Surface");
            var atmoDock = new SuitDockAssignment();
            var jetDock = new SuitDockAssignment();
            jetDock.SetSuitType("Jet");

            atmoDock.SetGroup(network.Id);
            jetDock.SetGroup(network.Id);

            Assert.Same(network, SuitNetworkManager.Instance.Get(atmoDock.GroupId));
            Assert.Same(network, SuitNetworkManager.Instance.Get(jetDock.GroupId));
        }

        [Fact]
        public void CreateRenameDeleteAndLookupOperateOnGlobalGroups()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("  Surface  ");

            Assert.Equal("Surface", network.Name);
            Assert.Equal(SuitPermission.Allow, network.DefaultPermission);

            SuitNetworkManager.Instance.Rename(network.Id, "  Expedition  ");
            Assert.Equal("Expedition", network.Name);

            SuitNetworkManager.Instance.Delete(network.Id);
            Assert.Null(SuitNetworkManager.Instance.Get(network.Id));
            Assert.Empty(SuitNetworkManager.Instance.Networks);
        }

        [Fact]
        public void DeletingNetworkUnassignsAllDocksInThatNetwork()
        {
            Components.BuildingCompletes.Clear();
            try
            {
                SuitNetworkManager manager = SuitNetworkManager.Instance;
                SuitNetwork deleted = manager.Create("Shared");
                SuitNetwork retained = manager.Create("Other");
                var firstDock = new SuitDockAssignment();
                var secondDock = new SuitDockAssignment();
                var otherDock = new SuitDockAssignment();
                firstDock.SetGroup(deleted.Id);
                secondDock.SetGroup(deleted.Id);
                otherDock.SetGroup(retained.Id);

                AddDock(firstDock);
                AddDock(secondDock);
                AddDock(otherDock);
                string savedNetworks = manager.Serialize();

                manager.Delete(deleted.Id);

                Assert.Null(firstDock.GroupId);
                Assert.Null(secondDock.GroupId);
                Assert.Equal(retained.Id, otherDock.GroupId);

                manager.Deserialize(savedNetworks);
                Assert.Null(firstDock.GroupId);
                Assert.Null(secondDock.GroupId);
                Assert.Equal(retained.Id, otherDock.GroupId);
            }
            finally
            {
                Components.BuildingCompletes.Clear();
            }
        }

        [Fact]
        public void DefaultAndDuplicantOverridesAreUpdatedAndCleared()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Flight");

            SuitNetworkManager.Instance.SetDefaultPermission(network.Id, SuitPermission.Disallow);
            Assert.False(network.IsAllowed("A"));

            SuitNetworkManager.Instance.SetOverride(network.Id, "A", SuitPermission.Allow);
            Assert.True(network.IsAllowed("A"));
            Assert.False(network.IsAllowed("B"));

            SuitNetworkManager.Instance.SetOverride(network.Id, "A", null);
            Assert.False(network.IsAllowed("A"));

            SuitNetworkManager.Instance.SetOverride("missing", "A", SuitPermission.Allow);
        }

        [Fact]
        public void SerializationMigratesLegacySuitSpecificGroupsIntoOneList()
        {
            const string json = "[{\"Id\":\"atmo-id\",\"Name\":\"Hab\",\"SuitType\":\"Atmo\"," +
                "\"DefaultPermission\":0,\"Overrides\":{}},{\"Id\":\"jet-id\",\"Name\":\"Hab\"," +
                "\"SuitType\":\"Jet\",\"DefaultPermission\":1,\"Overrides\":{\"42\":0}}]";
            SuitNetworkManager.Clear();
            SuitNetworkManager.Instance.Deserialize(json);

            SuitNetwork restoredAtmo = SuitNetworkManager.Instance.Get("atmo-id");
            SuitNetwork restoredJet = SuitNetworkManager.Instance.Get("jet-id");
            Assert.Equal("Hab", restoredAtmo.Name);
            Assert.Equal("Hab (Jet)", restoredJet.Name);
            Assert.Equal(SuitPermission.Allow, restoredAtmo.DefaultPermission);
            Assert.Equal(SuitPermission.Disallow, restoredJet.DefaultPermission);
            Assert.True(restoredJet.IsAllowed("42"));
            Assert.False(restoredJet.IsAllowed("other"));
            Assert.Equal(2, SuitNetworkManager.Instance.Networks.Count);

            string migrated = SuitNetworkManager.Instance.Serialize();
            SuitNetworkManager.Clear();
            SuitNetworkManager.Instance.Deserialize(migrated);
            Assert.Equal("Hab (Jet)", SuitNetworkManager.Instance.Get("jet-id").Name);
        }

        [Fact]
        public void MalformedAndEmptySaveDataSafelyClearNetworks()
        {
            SuitNetworkManager.Instance.Create("Keep");
            SuitNetworkManager.Instance.Deserialize("{bad json");
            Assert.Empty(SuitNetworkManager.Instance.Networks);

            SuitNetworkManager.Instance.Create("Keep");
            SuitNetworkManager.Instance.Deserialize("");
            Assert.Empty(SuitNetworkManager.Instance.Networks);
        }

        [Fact]
        public void SuitNetworkWithNoNameGetsAStableDefaultName()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create(" ");
            Assert.Equal("Suit Network", network.Name);
        }

        [Fact]
        public void ScreenModelCreatesAssignsRenamesAndDeletesNetworks()
        {
            var assignment = new SuitDockAssignment();
            assignment.SetSuitType("Jet");
            var screen = new SuitNetworkScreenModel(assignment);

            SuitNetwork network = screen.CreateNetwork("Workshop");
            Assert.Null(screen.AssignedNetworkId);
            Assert.Same(network, SuitNetworkManager.Instance.Get(network.Id));

            screen.AssignNetwork(network.Id);
            Assert.Equal(network.Id, screen.AssignedNetworkId);

            screen.RenameNetwork(network.Id, "Exploration");
            Assert.Equal("Exploration", screen.AssignedNetwork.Name);

            screen.DeleteNetwork(network.Id);
            Assert.Null(screen.AssignedNetworkId);
            Assert.Null(SuitNetworkManager.Instance.Get(network.Id));
        }

        [Fact]
        public void ScreenModelEditsDefaultsAndCanResetDuplicantOverrides()
        {
            var assignment = new SuitDockAssignment();
            SuitNetwork network = SuitNetworkManager.Instance.Create("Surface");
            assignment.SetGroup(network.Id);
            var screen = new SuitNetworkScreenModel(assignment);

            screen.SetDefaultPermission(SuitPermission.Disallow);
            Assert.False(network.IsAllowed("dupe-1"));

            screen.SetDuplicantPermission(network.Id, "dupe-1", SuitPermission.Allow);
            Assert.Equal(SuitPermission.Allow, screen.GetDuplicantPermission(network.Id, "dupe-1"));
            Assert.True(network.IsAllowed("dupe-1"));
            Assert.False(network.IsAllowed("dupe-2"));

            screen.SetDuplicantPermission(network.Id, "dupe-1", null);
            Assert.Null(screen.GetDuplicantPermission(network.Id, "dupe-1"));
            Assert.False(network.IsAllowed("dupe-1"));
        }

        [Fact]
        public void ScreenModelChangesTheDefaultForTheSelectedNetwork()
        {
            var assignment = new SuitDockAssignment();
            SuitNetwork assigned = SuitNetworkManager.Instance.Create("Assigned");
            SuitNetwork selected = SuitNetworkManager.Instance.Create("Selected");
            assignment.SetGroup(assigned.Id);
            var screen = new SuitNetworkScreenModel(assignment);

            screen.SetDefaultPermission(selected.Id, SuitPermission.Disallow);

            Assert.Equal(SuitPermission.Allow, assigned.DefaultPermission);
            Assert.Equal(SuitPermission.Disallow, selected.DefaultPermission);
        }

        [Fact]
        public void GlobalManagerModelCreatesAndEditsSharedGroups()
        {
            var screen = new SuitNetworkScreenModel();

            Assert.Null(screen.AssignedNetworkId);
            Assert.Empty(screen.Networks);

            SuitNetwork network = screen.CreateNetwork("Explorer");
            screen.SetDefaultPermission(network.Id, SuitPermission.Disallow);
            screen.RenameNetwork(network.Id, "Jet Explorer");

            Assert.Equal("Jet Explorer", network.Name);
            Assert.Equal(SuitPermission.Disallow, network.DefaultPermission);
            Assert.Null(screen.AssignedNetworkId);
            Assert.Same(network, SuitNetworkManager.Instance.Get(network.Id));

            screen.DeleteNetwork(network.Id);
            Assert.Null(SuitNetworkManager.Instance.Get(network.Id));
        }

        [Fact]
        public void DuplicantPermissionCyclesBetweenDefaultAndItsOpposite()
        {
            var assignment = new SuitDockAssignment();
            SuitNetwork network = SuitNetworkManager.Instance.Create("Surface");
            assignment.SetGroup(network.Id);
            var screen = new SuitNetworkScreenModel(assignment);

            Assert.Equal(SuitPermission.Disallow,
                screen.CycleDuplicantPermission(network.Id, "dupe-1"));
            Assert.Null(screen.CycleDuplicantPermission(network.Id, "dupe-1"));
            Assert.Null(screen.GetDuplicantPermission(network.Id, "dupe-1"));

            screen.SetDefaultPermission(network.Id, SuitPermission.Disallow);
            Assert.Equal(SuitPermission.Allow,
                screen.CycleDuplicantPermission(network.Id, "dupe-1"));
            Assert.Null(screen.CycleDuplicantPermission(network.Id, "dupe-1"));
        }

        [Fact]
        public void ChangingTheDefaultClearsOverridesThatNowInherit()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetOverride(network.Id, "dupe-1", SuitPermission.Disallow);
            SuitNetworkManager.Instance.SetDefaultPermission(network.Id, SuitPermission.Disallow);

            Assert.False(network.Overrides.ContainsKey("dupe-1"));
        }

        private static void AddDock(SuitDockAssignment assignment)
        {
            var building = new BuildingComplete();
            building.gameObject.SetComponent(assignment);
            Components.BuildingCompletes.Add(building);
        }
    }

}
