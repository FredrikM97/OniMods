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
            foreach (SuitDockAssignment dock in SuitDockAssignment.SpawnedDocks.ToArray())
                dock.TestCleanUp();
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
            Assert.Equal(SuitPermission.Disallow, network.DefaultPermission);
            Assert.False(network.IsAllowed("42"));

            Assert.True(SuitNetworkManager.Instance.TryRename(network.Id, "  Expedition  ", out _));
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
        public void LoadingPreservesAllowedGroupsWhileNewGroupsDisallowAccess()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            manager.Deserialize("[{\"Id\":\"existing\",\"Name\":\"Existing\",\"DefaultPermission\":0}]");
            SuitNetwork created = manager.Create("New");
            string saved = manager.Serialize();

            manager.Deserialize(saved);

            Assert.True(manager.Get("existing").IsAllowed("42"));
            Assert.False(manager.Get(created.Id).IsAllowed("42"));
        }

        [Fact]
        public void NetworkAvailabilityTracksCreationDeletionAndLoading()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            Assert.False(manager.HasNetworks);
            SuitNetwork network = manager.Create("Surface");
            string saved = manager.Serialize();
            Assert.True(manager.HasNetworks);
            manager.Delete(network.Id);
            Assert.False(manager.HasNetworks);
            manager.Deserialize(saved);
            Assert.True(manager.HasNetworks);
            manager.Deserialize("");
            Assert.False(manager.HasNetworks);
        }

        [Fact]
        public void GroupChangesAreSerializedWhenTheGameSaves()
        {
            var world = new SuitWorldData();
            try
            {
                Assert.True(Attribute.IsDefined(SerializeMethod(),
                    typeof(System.Runtime.Serialization.OnSerializingAttribute)));
                world.TestSpawn();
                SuitNetwork network = SuitNetworkManager.Instance.Create("Surface");
                Assert.Equal("", ReadSavedGroups(world));

                SerializeWorld(world);
                string firstSave = ReadSavedGroups(world);
                Assert.Contains("\"Name\":\"Surface\"", firstSave);

                Assert.True(SuitNetworkManager.Instance.TryRename(network.Id, "Expedition", out _));
                Assert.Equal(firstSave, ReadSavedGroups(world));
                SerializeWorld(world);
                Assert.Contains("\"Name\":\"Expedition\"", ReadSavedGroups(world));
            }
            finally
            {
                world.TestCleanUp();
            }
        }

        [Fact]
        public void FailedLoadDoesNotOverwriteSavedGroupData()
        {
            var world = new SuitWorldData();
            try
            {
                SavedGroupsField().SetValue(world, "{bad json");
                Assert.Throws<Newtonsoft.Json.JsonReaderException>(() => world.TestSpawn());
                SuitNetworkManager.Instance.Create("New");
                SerializeWorld(world);
                Assert.Equal("{bad json", ReadSavedGroups(world));
            }
            finally
            {
                world.TestCleanUp();
            }
        }

        [Fact]
        public void SavingPrunesLoadedCorpseAndMissingDuplicantOverridesEvenWhenGroupsAreNotDirty()
        {
            var world = new SuitWorldData();
            KPrefabIDTracker tracker = KPrefabIDTracker.Get();
            try
            {
                tracker.Instances[42] = new KPrefabID { InstanceID = 42 };
                tracker.Instances[43] = new KPrefabID { InstanceID = 43 };
                tracker.Instances[44] = new KPrefabID { InstanceID = 44 };
                world.TestSpawn();
                SuitNetworkManager manager = SuitNetworkManager.Instance;
                SuitNetwork group = manager.Create("Surface");
                foreach (int id in new[] { 42, 43, 44 })
                    manager.SetOverride(group.Id, id.ToString(), SuitPermission.Disallow);
                SerializeWorld(world);

                tracker.Instances[43].Dead = true;
                tracker.Instances.Remove(44);
                SerializeWorld(world);
                string saved = ReadSavedGroups(world);
                manager.Deserialize(saved);

                Assert.Equal(SuitPermission.Disallow, manager.Get(group.Id).GetOverride("42"));
                Assert.Null(manager.Get(group.Id).GetOverride("43"));
                Assert.Null(manager.Get(group.Id).GetOverride("44"));
            }
            finally
            {
                tracker.Instances.Clear();
                world.TestCleanUp();
            }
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
        public void CreatingGroupsMakesNamesUniqueIgnoringCaseAndWhitespace()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            SuitNetwork first = manager.Create("Surface");
            SuitNetwork second = manager.Create(" surface ");
            SuitNetwork third = manager.Create("SURFACE");

            Assert.Equal("Surface", first.Name);
            Assert.Equal("surface (2)", second.Name);
            Assert.Equal("SURFACE (3)", third.Name);
        }

        [Theory]
        [InlineData("Surface")]
        [InlineData(" surface ")]
        [InlineData("SURFACE")]
        public void RenamingToAnExistingNameIsRejectedWithoutChangingGroups(string name)
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            manager.Create("Surface");
            SuitNetwork second = manager.Create("Other");
            string before = manager.Serialize();

            Assert.False(manager.TryRename(second.Id, name, out string error));
            Assert.Contains("already exists", error);
            Assert.Equal(before, manager.Serialize());

            Assert.True(manager.TryRename(second.Id, "  oTHER  ", out error));
            Assert.Null(error);
            Assert.Equal("oTHER", second.Name);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void RenamingToAnEmptyNameIsRejectedWithAnError(string name)
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            Assert.False(SuitNetworkManager.Instance.TryRename(group.Id, name, out string error));
            Assert.False(string.IsNullOrWhiteSpace(error));
            Assert.Equal("Surface", group.Name);
        }

        [Fact]
        public void DuplicateSavedNamesAreRepairedWithoutTakingExistingSuffixes()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            manager.Deserialize("[{\"Id\":\"first\",\"Name\":\" Surface \"}," +
                "{\"Id\":\"second\",\"Name\":\"surface\",\"DefaultPermission\":1,\"Overrides\":{\"42\":0}}," +
                "{\"Id\":\"reserved\",\"Name\":\"surface (2)\"}]");

            for (int reload = 0; reload < 2; reload++)
            {
                Assert.Equal("Surface", manager.Get("first").Name);
                Assert.Equal("surface (3)", manager.Get("second").Name);
                Assert.Equal("surface (2)", manager.Get("reserved").Name);
                Assert.True(manager.Get("first").IsAllowed("43"));
                Assert.True(manager.Get("second").IsAllowed("42"));
                Assert.False(manager.Get("second").IsAllowed("43"));
                Assert.Equal(3, manager.Networks.Count);
                manager.Deserialize(manager.Serialize());
            }
        }

        [Fact]
        public void LegacyMigrationPreservesModernNamesAndAvoidsTheirSuffixes()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            manager.Deserialize("[{\"Id\":\"modern\",\"Name\":\"Hab\"}," +
                "{\"Id\":\"modern-suffix\",\"Name\":\"Hab (Atmo)\"}," +
                "{\"Id\":\"legacy\",\"Name\":\"Hab\",\"SuitType\":\"Atmo\"}]");

            Assert.Equal("Hab", manager.Get("modern").Name);
            Assert.Equal("Hab (Atmo)", manager.Get("modern-suffix").Name);
            Assert.Equal("Hab (Atmo 2)", manager.Get("legacy").Name);
        }

        [Fact]
        public void MalformedSaveDataFailsWithoutDiscardingExistingNetworks()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Keep");
            Assert.Throws<Newtonsoft.Json.JsonReaderException>(
                () => SuitNetworkManager.Instance.Deserialize("{bad json"));
            Assert.Same(network, SuitNetworkManager.Instance.Get(network.Id));
            Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() =>
                SuitNetworkManager.Instance.Deserialize("[{\"Id\":\"bad\",\"Overrides\":null}]"));
            Assert.Same(network, SuitNetworkManager.Instance.Get(network.Id));
        }

        [Theory]
        [InlineData("[null]")]
        [InlineData("[{\"Id\":\"\"}]")]
        [InlineData("[{\"Id\":\"  \"}]")]
        [InlineData("[{\"Id\":\"same\"},{\"Id\":\"same\"}]")]
        public void InvalidGroupRecordsFailWithoutDiscardingExistingOrSavedData(string json)
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Keep");
            var world = new SuitWorldData();
            try
            {
                SavedGroupsField().SetValue(world, json);
                Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => world.TestSpawn());
                Assert.Same(network, SuitNetworkManager.Instance.Get(network.Id));
                SerializeWorld(world);
                Assert.Equal(json, ReadSavedGroups(world));
            }
            finally
            {
                world.TestCleanUp();
            }
        }

        [Fact]
        public void EmptySaveDataClearsNetworks()
        {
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
        public void DeletingARenamedGroupClearsItsDockAssignment()
        {
            var assignment = new SuitDockAssignment();
            assignment.SetSuitType("Jet");
            SuitNetworkManager manager = SuitNetworkManager.Instance;

            SuitNetwork network = manager.Create("Workshop");
            Assert.Null(assignment.GroupId);
            Assert.Same(network, manager.Get(network.Id));

            assignment.SetGroup(network.Id);
            Assert.Equal(network.Id, assignment.GroupId);

            Assert.True(manager.TryRename(network.Id, "Exploration", out _));
            Assert.Equal("Exploration", assignment.Network.Name);

            manager.Delete(network.Id);
            Assert.Null(assignment.GroupId);
            Assert.Null(manager.Get(network.Id));
        }

        [Fact]
        public void ChangingAnotherGroupsDefaultDoesNotChangeTheAssignedGroup()
        {
            var assignment = new SuitDockAssignment();
            SuitNetwork assigned = SuitNetworkManager.Instance.Create("Assigned");
            SuitNetwork selected = SuitNetworkManager.Instance.Create("Selected");
            assignment.SetGroup(assigned.Id);
            SuitNetworkManager.Instance.SetDefaultPermission(selected.Id, SuitPermission.Allow);

            Assert.Equal(SuitPermission.Disallow, assigned.DefaultPermission);
            Assert.Equal(SuitPermission.Allow, selected.DefaultPermission);
        }

        [Fact]
        public void DuplicantPermissionCyclesBetweenDefaultAndItsOpposite()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            SuitNetwork network = manager.Create("Surface");

            Assert.Equal(SuitPermission.Allow,
                manager.CycleOverride(network.Id, "dupe-1"));
            Assert.True(network.IsAllowed("dupe-1"));
            Assert.Null(manager.CycleOverride(network.Id, "dupe-1"));
            Assert.Null(network.GetOverride("dupe-1"));
            Assert.False(network.IsAllowed("dupe-1"));

            manager.SetDefaultPermission(network.Id, SuitPermission.Allow);
            Assert.Equal(SuitPermission.Disallow,
                manager.CycleOverride(network.Id, "dupe-1"));
            Assert.False(network.IsAllowed("dupe-1"));
            Assert.Null(manager.CycleOverride(network.Id, "dupe-1"));
            Assert.True(network.IsAllowed("dupe-1"));
        }

        [Fact]
        public void CyclingAnOverrideEqualToTheDefaultCreatesAnOppositeOverride()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            SuitNetwork network = manager.Create("Surface");
            manager.SetOverride(network.Id, "dupe-1", SuitPermission.Disallow);

            Assert.Equal(SuitPermission.Allow, manager.CycleOverride(network.Id, "dupe-1"));
            Assert.True(network.IsAllowed("dupe-1"));
        }

        [Fact]
        public void ChangingTheDefaultClearsOverridesThatNowInherit()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetOverride(network.Id, "dupe-1", SuitPermission.Disallow);
            SuitNetworkManager.Instance.SetDefaultPermission(network.Id, SuitPermission.Disallow);

            Assert.False(network.Overrides.ContainsKey("dupe-1"));
        }

        [Fact]
        public void SettingTheSameDefaultStillClearsRedundantOverrides()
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
            assignment.TestSpawn();
        }

        private static System.Reflection.FieldInfo SavedGroupsField()
        {
            return typeof(SuitWorldData).GetField("savedGroups",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        }

        private static string ReadSavedGroups(SuitWorldData world)
        {
            return (string)SavedGroupsField().GetValue(world);
        }

        private static void SerializeWorld(SuitWorldData world)
        {
            SerializeMethod().Invoke(world, null);
        }

        private static System.Reflection.MethodInfo SerializeMethod()
        {
            return typeof(SuitWorldData).GetMethod("OnSerialize",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        }
    }

}
