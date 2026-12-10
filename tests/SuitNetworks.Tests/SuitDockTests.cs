namespace SuitNetworks
{
    public sealed class SuitDockTests : IDisposable
    {
        public SuitDockTests()
        {
            SuitNetworkManager.Clear();
            new SuitNetworksOptions().OnOptionsChanged();
        }

        public void Dispose()
        {
            foreach (SuitDockAssignment dock in SuitDockAssignment.SpawnedDocks.ToArray())
                dock.TestCleanUp();
            SuitNetworkManager.Clear();
            new SuitNetworksOptions().OnOptionsChanged();
        }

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
        public void AssignmentSurvivesSpawningBeforeGroupsAreRestored()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            SuitNetwork network = manager.Create("Shared");
            string saved = manager.Serialize();
            var dock = new SuitDockAssignment();
            dock.SetGroup(network.Id);

            SuitNetworkManager.Clear();
            dock.TestSpawn();
            Assert.Null(dock.GroupId);
            Assert.Null(dock.Network);

            int revision = SuitDockAssignment.Revision;
            manager.Deserialize(saved);
            Assert.NotEqual(revision, SuitDockAssignment.Revision);
            Assert.Contains(dock, SuitDockAssignment.SpawnedDocks);
            Assert.Equal(network.Id, dock.GroupId);
            Assert.Same(manager.Get(network.Id), dock.Network);
        }

        [Fact]
        public void SuitTypeCanBeInitializedAfterAssignmentSpawns()
        {
            var dock = new SuitDockAssignment();
            dock.TestSpawn();
            dock.SetSuitType("Jet");
            Assert.Equal("Jet", dock.SuitType);
        }

        [Fact]
        public void DockRegistryInvalidatesOnChangesAndRemovesCleanedUpDocks()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var dock = new SuitDockAssignment();
            Assert.DoesNotContain(dock, SuitDockAssignment.SpawnedDocks);
            dock.TestSpawn();
            Assert.Contains(dock, SuitDockAssignment.SpawnedDocks);

            int revision = SuitDockAssignment.Revision;
            dock.SetGroup(group.Id);
            Assert.NotEqual(revision, SuitDockAssignment.Revision);
            revision = SuitDockAssignment.Revision;
            dock.SetGroup(group.Id);
            Assert.Equal(revision, SuitDockAssignment.Revision);

            dock.TestCleanUp();
            Assert.DoesNotContain(dock, SuitDockAssignment.SpawnedDocks);
            Assert.NotEqual(revision, SuitDockAssignment.Revision);
        }

        [Fact]
        public void AssociationTracksNetworkAndSuitTypeUntilCleared()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Jet", group.Id);

            Assert.True(association.IsWearingSuit);
            Assert.Equal("Jet", association.SuitType);
            Assert.Equal(group.Id, association.NetworkId);

            association.Clear();
            Assert.False(association.IsWearingSuit);
            Assert.Null(association.SuitType);
            Assert.Null(association.NetworkId);
        }

        [Fact]
        public void DeathClearsPermissionOverridesEvenWithoutAPreviousSuitPickup()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            SuitNetwork first = manager.Create("First");
            SuitNetwork second = manager.Create("Second");
            manager.SetOverride(first.Id, "42", SuitPermission.Disallow);
            manager.SetOverride(second.Id, "42", SuitPermission.Disallow);
            manager.SetOverride(first.Id, "43", SuitPermission.Disallow);
            var duplicant = new UnityEngine.GameObject();
            duplicant.SetComponent(new KPrefabID { InstanceID = 42 });
            SuitNetworkAssociation association = duplicant.AddComponent<SuitNetworkAssociation>();
            association.TestPrefabInit();
            association.TestSpawn();

            association.Trigger((int)GameHashes.Died);

            Assert.Null(first.GetOverride("42"));
            Assert.Null(second.GetOverride("42"));
            Assert.Equal(SuitPermission.Disallow, first.GetOverride("43"));
        }

        [Fact]
        public void AssociationNormalizesMissingSuitTypeAndNetwork()
        {
            var association = new SuitNetworkAssociation();
            association.SetNetwork("", "");

            Assert.Equal("Atmo", association.SuitType);
            Assert.Null(association.NetworkId);
        }

        [Fact]
        public void ReturnFindsAvailableDockWithMatchingGroupAndSuitType()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetwork other = SuitNetworkManager.Instance.Create("Other");
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Jet", group.Id);

            var unavailable = CreateLocker("Jet", group.Id);
            unavailable.Available = false;
            var wrongGroup = CreateLocker("Jet", other.Id);
            var wrongType = CreateLocker("Atmo", group.Id);
            var matching = CreateLocker("Jet", group.Id);

            Assert.Same(matching, SuitNetworkRules.FindReturnLocker(
                new[] { unavailable, wrongGroup, wrongType, matching }, association));
            Assert.Null(SuitNetworkRules.FindReturnLocker(
                new[] { unavailable, wrongGroup, wrongType }, association));
            Assert.Same(unavailable, SuitNetworkRules.FindReturnLocker(
                new[] { wrongGroup, wrongType, unavailable }, association, requireVacancy: false));
            Assert.Null(SuitNetworkRules.FindReturnLocker(
                new[] { wrongGroup, wrongType }, association, requireVacancy: false));
        }

        [Fact]
        public void UntrackedSuitsCanReturnToAnyAvailableDock()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var locker = CreateLocker("Jet", group.Id);
            var association = new SuitNetworkAssociation();

            Assert.Same(locker, SuitNetworkRules.FindReturnLocker(new[] { locker }, null));
            Assert.Same(locker, SuitNetworkRules.FindReturnLocker(new[] { locker }, association));
        }

        [Fact]
        public void TrackedSuitCannotReturnToAnUnassignedDock()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Atmo", group.Id);

            Assert.False(association.CanReturnTo(null));
            Assert.False(association.CanReturnTo(new SuitDockAssignment()));
        }

        [Fact]
        public void UnassignedPickupCannotReturnToAnAssignedDock()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Jet", null);
            var assigned = CreateLocker("Jet", group.Id);
            var unassigned = CreateLocker("Jet", null);

            Assert.False(association.CanReturnTo(assigned.GetComponent<SuitDockAssignment>()));
            Assert.True(association.CanReturnTo(unassigned.GetComponent<SuitDockAssignment>()));
            Assert.Same(unassigned, SuitNetworkRules.FindReturnLocker(
                new[] { assigned, unassigned }, association));
            Assert.False(association.CanReturnTo(new SuitDockAssignment()));
        }

        [Fact]
        public void DeletingPickupGroupAllowsOnlyUnassignedReturns()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            SuitNetwork source = manager.Create("Surface");
            SuitNetwork other = manager.Create("Other");
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Jet", source.Id);
            var unassigned = CreateLocker("Jet", null);
            var otherGroup = CreateLocker("Jet", other.Id);
            Assert.False(association.CanReturnTo(unassigned.GetComponent<SuitDockAssignment>()));

            manager.Delete(source.Id);

            Assert.Null(association.NetworkId);
            Assert.True(association.IsWearingSuit);
            Assert.True(association.CanReturnTo(unassigned.GetComponent<SuitDockAssignment>()));
            Assert.False(association.CanReturnTo(otherGroup.GetComponent<SuitDockAssignment>()));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SuccessfulPickupStoresTheGroupOnTheDuplicantNotTheSuit(bool assigned)
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetDefaultPermission(group.Id, SuitPermission.Allow);
            var locker = CreateLocker("Jet", assigned ? group.Id : null);
            var suit = new Assignable();
            var outfit = new KPrefabID();
            outfit.gameObject.SetComponent(suit);
            locker.StoredOutfit = outfit;
            var target = new UnityEngine.GameObject();
            var equipment = new Equipment { Target = target };

            Assert.True(SuitPickupPatch.Prefix(locker, equipment, out KPrefabID state));
            equipment.Suit = suit;
            SuitPickupPatch.Postfix(locker, equipment, state);

            SuitNetworkAssociation association = target.GetComponent<SuitNetworkAssociation>();
            Assert.NotNull(association);
            Assert.True(association.IsWearingSuit);
            Assert.Equal(assigned ? group.Id : null, association.NetworkId);
            Assert.Equal("Jet", association.SuitType);
            Assert.Null(outfit.GetComponent<SuitNetworkAssociation>());
        }

        [Fact]
        public void FailedPickupDoesNotReplaceTheDuplicantsPreviousGroup()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Atmo", group.Id);
            var target = new UnityEngine.GameObject();
            target.SetComponent(association);
            var equipment = new Equipment { Target = target, Suit = new Assignable() };
            var locker = CreateLocker("Jet", null);
            var outfit = new KPrefabID();
            outfit.gameObject.SetComponent(new Assignable());
            locker.StoredOutfit = outfit;

            Assert.True(SuitPickupPatch.Prefix(locker, equipment, out KPrefabID state));
            SuitPickupPatch.Postfix(locker, equipment, state);

            Assert.Equal(group.Id, association.NetworkId);
            Assert.Equal("Atmo", association.SuitType);
        }

        [Fact]
        public void DisallowedPickupDoesNotCreateAnAssociation()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetDefaultPermission(group.Id, SuitPermission.Disallow);
            var locker = CreateLocker("Atmo", group.Id);
            locker.StoredOutfit = new KPrefabID();
            var target = new UnityEngine.GameObject();
            var equipment = new Equipment { Target = target };

            Assert.False(SuitPickupPatch.Prefix(locker, equipment, out KPrefabID state));
            SuitPickupPatch.Postfix(locker, equipment, state);

            Assert.Null(state);
            Assert.Null(target.GetComponent<SuitNetworkAssociation>());
        }

        [Fact]
        public void ReturnMatchingDoesNotConfuseSeparatorsInTypeAndGroupIds()
        {
            SuitNetworkManager.Instance.Deserialize("[{\"Id\":\"a:b\",\"Name\":\"Destination\"}]");
            var destination = new SuitDockAssignment();
            destination.SetSuitType("Jet");
            destination.SetGroup("a:b");
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Jet:a", "b");

            Assert.False(association.CanReturnTo(destination));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void MismatchedGroupedReturnNeverDropsTheSuit(bool allowDrops)
        {
            new SuitNetworksOptions { AllowDroppingGroupedSuits = allowDrops }.OnOptionsChanged();
            SuitNetwork source = SuitNetworkManager.Instance.Create("Source");
            SuitNetwork destination = SuitNetworkManager.Instance.Create("Destination");
            var locker = CreateLocker("Atmo", destination.Id);
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Atmo", source.Id);
            var target = new UnityEngine.GameObject();
            target.SetComponent(association);
            var suit = new Assignable();
            var equipment = new Equipment { Target = target, Suit = suit };

            Assert.False(SuitReturnPatch.Prefix(locker, equipment));
            Assert.False(suit.Unassigned);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void GroupedReturnOnlyUsesVanillaHandlingAtVacantMatchingDock(bool available)
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var locker = CreateLocker("Atmo", group.Id);
            locker.Available = available;
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Atmo", group.Id);
            var target = new UnityEngine.GameObject();
            target.SetComponent(association);
            var suit = new Assignable();
            var equipment = new Equipment { Target = target, Suit = suit };

            Assert.Equal(available, SuitReturnPatch.Prefix(locker, equipment));
            Assert.False(suit.Unassigned);
        }

        [Fact]
        public void UnassignedPickupCannotBeReturnedToAnAssignedDock()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var locker = CreateLocker("Atmo", group.Id);
            var target = new UnityEngine.GameObject();
            target.AddComponent<SuitNetworkAssociation>().SetNetwork("Atmo", null);
            var suit = new Assignable();
            var equipment = new Equipment { Target = target, Suit = suit };

            Assert.False(SuitReturnPatch.Prefix(locker, equipment));
            Assert.False(suit.Unassigned);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void ReturnNavigationRequiresMatchingDockAndHonorsBothSettings(bool allowDrops, bool vacancyRequired)
        {
            new SuitNetworksOptions { AllowDroppingGroupedSuits = allowDrops }.OnOptionsChanged();
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var target = new UnityEngine.GameObject();
            target.AddComponent<KPrefabID>().InstanceID = 42;
            var association = target.AddComponent<SuitNetworkAssociation>();
            association.SetNetwork("Atmo", group.Id);

            Assert.False(SuitNetworkNavigation.CanReturnAt(42, 100, vacancyRequired));
            var docks = new List<(string SuitType, string GroupId, bool Available, bool HasUsableSuit)>
            {
                ("Atmo", null, true, false), ("Atmo", "other-group", true, false),
                ("Jet", group.Id, true, false)
            };
            SuitNetworkNavigation.UpdateDocks(100, docks);
            Assert.False(SuitNetworkNavigation.CanReturnAt(42, 100, vacancyRequired));

            docks.Add(("Atmo", group.Id, false, true));
            SuitNetworkNavigation.UpdateDocks(100, docks);
            Assert.Equal(allowDrops && !vacancyRequired,
                SuitNetworkNavigation.CanReturnAt(42, 100, vacancyRequired));

            docks[docks.Count - 1] = ("Atmo", group.Id, true, false);
            SuitNetworkNavigation.UpdateDocks(100, docks);
            Assert.True(SuitNetworkNavigation.CanReturnAt(42, 100, vacancyRequired));
            docks.Clear();
            Assert.True(SuitNetworkNavigation.CanReturnAt(42, 100, vacancyRequired));
            SuitNetworkNavigation.UpdateDocks(100, docks);
            Assert.False(SuitNetworkNavigation.CanReturnAt(42, 100, vacancyRequired));

            association.Clear();
            Assert.True(SuitNetworkNavigation.CanReturnAt(42, 100, vacancyRequired));
        }

        [Fact]
        public void ReturnNavigationAppliesLiveDropOptionOnlyAtAlwaysPermittedMatchingDocks()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var target = new UnityEngine.GameObject();
            target.AddComponent<KPrefabID>().InstanceID = 42;
            target.AddComponent<SuitNetworkAssociation>().SetNetwork("Atmo", group.Id);
            SuitNetworkNavigation.UpdateDocks(100, new[] { ("Atmo", group.Id, false, true) });

            Assert.True(SuitNetworkNavigation.CanReturnAt(42, 100, false));
            Assert.False(SuitNetworkNavigation.CanReturnAt(42, 100, true));

            new SuitNetworksOptions { AllowDroppingGroupedSuits = false }.OnOptionsChanged();
            Assert.False(SuitNetworkNavigation.CanReturnAt(42, 100, false));

            new SuitNetworksOptions { AllowDroppingGroupedSuits = true }.OnOptionsChanged();
            Assert.True(SuitNetworkNavigation.CanReturnAt(42, 100, false));
            Assert.False(SuitNetworkNavigation.CanReturnAt(42, 100, true));

            SuitNetworkNavigation.RemoveMarker(100);
            Assert.False(SuitNetworkNavigation.CanReturnAt(42, 100, false));
        }

        [Fact]
        public void DeletingPickupGroupRemovesStrictNavigationRestriction()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            var target = new UnityEngine.GameObject();
            target.AddComponent<KPrefabID>().InstanceID = 42;
            var association = target.AddComponent<SuitNetworkAssociation>();
            association.SetNetwork("Atmo", group.Id);
            Assert.False(SuitNetworkNavigation.CanReturnAt(42, 100, false));

            SuitNetworkManager.Instance.Delete(group.Id);

            Assert.False(association.RequiresMatchingDock);
            Assert.True(SuitNetworkNavigation.CanReturnAt(42, 100, false));
            Assert.True(association.IsWearingSuit);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(false, false)]
        public void PickupStateSurvivesReloadInEitherSpawnOrder(bool groupsFirst, bool grouped)
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            SuitNetwork source = manager.Create("Surface");
            SuitNetwork other = manager.Create("Other");
            var target = new UnityEngine.GameObject();
            target.AddComponent<KPrefabID>().InstanceID = 42;
            var original = target.AddComponent<SuitNetworkAssociation>();
            original.SetNetwork("Jet", grouped ? source.Id : null);
            var savedPickup = SavePickup(original);
            string savedGroups = manager.Serialize();
            SuitNetworkManager.Clear();

            var restoredTarget = new UnityEngine.GameObject();
            restoredTarget.AddComponent<KPrefabID>().InstanceID = 42;
            var restored = restoredTarget.AddComponent<SuitNetworkAssociation>();
            foreach (var entry in savedPickup)
                entry.Key.SetValue(restored, entry.Value);

            if (groupsFirst)
                RestoreGroups(savedGroups);
            restored.TestSpawn();
            if (!groupsFirst)
                RestoreGroups(savedGroups);

            Assert.True(restored.IsWearingSuit);
            Assert.Equal("Jet", restored.SuitType);
            Assert.Equal(grouped ? source.Id : null, restored.NetworkId);
            Assert.Equal(grouped, restored.RequiresMatchingDock);
            Assert.Equal(!grouped, SuitNetworkNavigation.CanReturnAt(42, 100, false));
            Assert.True(restored.CanReturnTo(
                CreateLocker("Jet", grouped ? source.Id : null).GetComponent<SuitDockAssignment>()));
            Assert.False(restored.CanReturnTo(
                CreateLocker("Jet", other.Id).GetComponent<SuitDockAssignment>()));

            restored.TestCleanUp();
            Assert.True(SuitNetworkNavigation.CanReturnAt(42, 100, false));
        }

        [Fact]
        public void ReloadingAPickupFromADeletedGroupKeepsItUnassigned()
        {
            SuitNetwork source = SuitNetworkManager.Instance.Create("Surface");
            var original = new SuitNetworkAssociation();
            original.SetNetwork("Jet", source.Id);
            SuitNetworkManager.Instance.Delete(source.Id);
            var savedPickup = SavePickup(original);
            SuitNetworkManager.Clear();

            var target = new UnityEngine.GameObject();
            target.AddComponent<KPrefabID>().InstanceID = 42;
            var restored = target.AddComponent<SuitNetworkAssociation>();
            foreach (var entry in savedPickup)
                entry.Key.SetValue(restored, entry.Value);
            restored.TestSpawn();
            RestoreGroups("[]");

            Assert.Null(restored.NetworkId);
            Assert.False(restored.RequiresMatchingDock);
            Assert.True(SuitNetworkNavigation.CanReturnAt(42, 100, false));
            Assert.True(restored.CanReturnTo(CreateLocker("Jet", null).GetComponent<SuitDockAssignment>()));
        }

        [Fact]
        public void UnequippingSuitClearsAssociationButOtherEquipmentDoesNot()
        {
            var association = new SuitNetworkAssociation();
            association.SetNetwork("Atmo", "network");
            var target = new UnityEngine.GameObject();
            target.SetComponent(association);
            var equipment = new Equipment { Target = target };

            SuitUnequipPatch.Postfix(equipment, new Equippable { slot = new object() });
            Assert.True(association.IsWearingSuit);

            SuitUnequipPatch.Postfix(equipment, new Equippable { slot = Db.Get().AssignableSlots.Suit });
            Assert.False(association.IsWearingSuit);
        }

        private static Dictionary<System.Reflection.FieldInfo, object> SavePickup(SuitNetworkAssociation association)
        {
            Assert.True(Attribute.IsDefined(typeof(SuitNetworkAssociation), typeof(KSerialization.SerializationConfigAttribute)));
            Assert.IsAssignableFrom<ISaveLoadable>(association);
            return typeof(SuitNetworkAssociation)
                .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Where(field => Attribute.IsDefined(field, typeof(KSerialization.SerializeAttribute)))
                .ToDictionary(field => field, field => field.GetValue(association));
        }

        private static void RestoreGroups(string saved)
        {
            SuitNetworkNavigation.BeginWorld();
            SuitNetworkManager.Instance.Deserialize(saved);
        }

        private static SuitLocker CreateLocker(string suitType, string groupId)
        {
            var locker = new SuitLocker();
            var assignment = new SuitDockAssignment();
            assignment.SetSuitType(suitType);
            assignment.SetGroup(groupId);
            locker.gameObject.SetComponent(assignment);
            return locker;
        }
    }
}
