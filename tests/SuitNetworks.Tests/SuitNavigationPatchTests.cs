namespace SuitNetworks
{
    public sealed class SuitNavigationPatchTests : IDisposable
    {
        public SuitNavigationPatchTests()
        {
            SuitNetworkManager.Clear();
            SuitNetworkNavigation.BeginWorld();
            Grid.ClearMarkers();
            new SuitNetworksOptions().OnOptionsChanged();
        }

        public void Dispose()
        {
            SuitNetworkManager.Clear();
            Grid.ClearMarkers();
            new SuitNetworksOptions().OnOptionsChanged();
        }

        [Fact]
        public async Task PickupPathChecksUseSnapshotsAndApplyPermissionChangesWithoutRescanningDocks()
        {
            SuitNetworkManager manager = SuitNetworkManager.Instance;
            SuitNetwork group = manager.Create("Surface");
            manager.SetDefaultPermission(group.Id, SuitPermission.Disallow);
            manager.SetOverride(group.Id, "42", SuitPermission.Allow);
            SuitMarker marker = CreateMarker();
            marker.Lockers.Add(CreateLocker(group.Id, vacant: false, ready: true));
            Publish(marker);

            await Task.Factory.StartNew(() =>
            {
                UnityEngine.GameObject.ForbidComponentAccess = true;
                try
                {
                    Assert.True(CanPickUp(marker.Cell, 42));
                    Assert.False(CanPickUp(marker.Cell, 43));
                    var workerList = new List<SuitLocker> { null };
                    Publish(marker, workerList);
                    Assert.True(CanPickUp(marker.Cell, 42));
                }
                finally
                {
                    UnityEngine.GameObject.ForbidComponentAccess = false;
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            manager.SetOverride(group.Id, "42", SuitPermission.Disallow);
            Assert.False(CanPickUp(marker.Cell, 42));
            manager.SetDefaultPermission(group.Id, SuitPermission.Allow);
            Assert.False(CanPickUp(marker.Cell, 42));
            Assert.True(CanPickUp(marker.Cell, 43));
            manager.SetOverride(group.Id, "42", null);
            Assert.True(CanPickUp(marker.Cell, 42));

            bool vanillaUnavailable = false;
            SuitMarkerPathAccessPatch.Postfix(marker.Cell, 42, ref vanillaUnavailable);
            Assert.False(vanillaUnavailable);
        }

        [Fact]
        public void ActionTimeLockerScansDoNotRepublishSnapshots()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetDefaultPermission(group.Id, SuitPermission.Allow);
            SuitMarker marker = CreateMarker();
            SuitLocker locker = CreateLocker(group.Id, vacant: false, ready: true);
            marker.Lockers.Add(locker);
            Publish(marker);
            Assert.True(CanPickUp(marker.Cell, 42));

            locker.UsableOutfit = null;
            SuitMarkerDockSnapshotPatch.Postfix(marker.Lockers, marker.Cell);
            Assert.True(CanPickUp(marker.Cell, 42));

            Publish(marker);
            Assert.False(CanPickUp(marker.Cell, 42));
            locker.UsableOutfit = new KPrefabID();
            SuitMarkerDockSnapshotPatch.Postfix(marker.Lockers, marker.Cell);
            Assert.False(CanPickUp(marker.Cell, 42));
        }

        [Fact]
        public void OxygenMaskReturnPathRequiresTheMatchingDock()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Pickup group");
            SuitNetwork other = SuitNetworkManager.Instance.Create("Other group");
            CreateWearer(group.Id);
            var marker = CreateMarker();
            marker.PathFlag = PathFinder.PotentialPath.Flags.HasOxygenMask;
            Grid.SetMarker(marker.Cell, Grid.SuitMarker.Flags.Operational, marker.PathFlag);
            SuitLocker locker = CreateLocker(other.Id, vacant: true, ready: false);
            marker.Lockers.Add(locker);
            Publish(marker);
            var path = ReturnPath(marker);
            bool result = true;

            Assert.False(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));
            Assert.False(result);

            locker.GetComponent<SuitDockAssignment>().SetGroup(group.Id);
            Publish(marker);
            result = true;
            Assert.True(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));
            Assert.True(result);
        }

        [Fact]
        public void UnassignedCheckpointDoesNotOverrideVanillaPickupAvailability()
        {
            SuitNetworkManager.Instance.Create("Another checkpoint");
            SuitMarker marker = CreateMarker();
            marker.Lockers.Add(CreateLocker(null, vacant: true, ready: false));

            Assert.True(CanPickUp(marker.Cell, 42));
            Publish(marker);
            Assert.True(CanPickUp(marker.Cell, 42));

            bool vanillaUnavailable = false;
            SuitMarkerPathAccessPatch.Postfix(marker.Cell, 42, ref vanillaUnavailable);
            Assert.False(vanillaUnavailable);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void UnassignedPickupAvoidsAssignedOnlyReturnCheckpoint(bool oxygenMask)
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Assigned");
            var duplicant = CreateWearer(null);
            SuitMarker marker = CreateMarker();
            if (oxygenMask)
            {
                marker.PathFlag = PathFinder.PotentialPath.Flags.HasOxygenMask;
                Grid.SetMarker(marker.Cell, Grid.SuitMarker.Flags.Operational, marker.PathFlag);
                duplicant.GetComponent<Navigator>().flags = marker.PathFlag;
            }
            SuitLocker assigned = CreateLocker(group.Id, vacant: true, ready: false);
            marker.Lockers.Add(assigned);
            Publish(marker);
            var path = ReturnPath(marker);
            bool result = true;

            Assert.False(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));
            Assert.False(result);
            Assert.False(SuitMarkerReturnPatch.Prefix(new StubSuitReaction
            {
                Marker = marker,
                Duplicant = duplicant
            }));
            Assert.Equal(1, duplicant.GetComponent<Navigator>().StopCalls);
            Assert.False(duplicant.GetComponent<MinionIdentity>().GetEquipment().Suit.Unassigned);

            marker.Lockers.Add(CreateLocker(null, vacant: true, ready: false));
            Publish(marker);
            result = true;
            Assert.True(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));
            Assert.True(result);
        }

        [Fact]
        public void UnassignedReturnDoesNotUseAssignedVacancyAtMixedCheckpoint()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Assigned");
            var duplicant = CreateWearer(null);
            SuitMarker marker = CreateMarker(vacancyRequired: true);
            marker.Lockers.Add(CreateLocker(group.Id, vacant: true, ready: false));
            SuitLocker unassigned = CreateLocker(null, vacant: false, ready: true);
            marker.Lockers.Add(unassigned);
            Publish(marker);
            var path = ReturnPath(marker);
            bool result = true;

            Assert.False(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));
            Assert.False(SuitMarkerReturnPatch.Prefix(new StubSuitReaction
            {
                Marker = marker,
                Duplicant = duplicant
            }));
            Assert.False(duplicant.GetComponent<MinionIdentity>().GetEquipment().Suit.Unassigned);

            unassigned.Available = true;
            Publish(marker);
            result = true;
            Assert.True(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));
        }

        [Fact]
        public void UnassignedPickupUsesVanillaReturnAtUnassignedCheckpoint()
        {
            SuitNetworkManager.Instance.Create("Another checkpoint");
            var duplicant = CreateWearer(null);
            SuitMarker marker = CreateMarker();
            marker.Lockers.Add(CreateLocker(null, vacant: true, ready: false));
            Publish(marker);
            var path = ReturnPath(marker);
            bool result = true;

            Assert.True(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));
            Assert.True(SuitMarkerReturnPatch.Prefix(new StubSuitReaction
            {
                Marker = marker,
                Duplicant = duplicant
            }));
        }

        [Fact]
        public void UnassignedReturnChoreRejectsAssignedDocks()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Assigned");
            var duplicant = CreateWearer(null);
            var worker = duplicant.AddComponent<WorkerBase>();
            SuitLocker locker = CreateLocker(group.Id, vacant: true, ready: false);
            var workable = locker.gameObject.AddComponent<SuitLocker.ReturnSuitWorkable>();
            var urgent = new WorkChore<SuitLocker.ReturnSuitWorkable>();
            var idle = new WorkChore<SuitLocker.ReturnSuitWorkable>();
            SuitReturnChoreAccessPatch.Postfix(workable, true, urgent, idle);
            var context = new Chore.Precondition.Context
            {
                consumerState = new ConsumerState { equipment = duplicant.GetComponent<MinionIdentity>().GetEquipment() }
            };
            var precondition = Assert.Single(urgent.Preconditions);

            Assert.False(precondition.Condition.fn(ref context, precondition.Data));
            Assert.False(SuitReturnChoreCompletionPatch.Prefix(workable, worker));

            locker.GetComponent<SuitDockAssignment>().SetGroup(null);
            Assert.True(precondition.Condition.fn(ref context, precondition.Data));
            Assert.True(SuitReturnChoreCompletionPatch.Prefix(workable, worker));
        }

        [Fact]
        public void ReadyUnassignedPickupIsAvailableWithoutGroupPermission()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetDefaultPermission(group.Id, SuitPermission.Disallow);
            SuitMarker marker = CreateMarker();
            marker.Lockers.Add(CreateLocker(group.Id, vacant: false, ready: true));
            SuitLocker unassigned = CreateLocker(null, vacant: true, ready: false);
            marker.Lockers.Add(unassigned);
            Publish(marker);
            Assert.False(CanPickUp(marker.Cell, 42));

            unassigned.UsableOutfit = new KPrefabID();
            Publish(marker);
            Assert.True(CanPickUp(marker.Cell, 42));

            unassigned.UsableOutfit = null;
            Publish(marker);
            Assert.False(CanPickUp(marker.Cell, 42));
        }

        [Theory]
        [InlineData("42", true)]
        [InlineData("042", false)]
        [InlineData("+42", false)]
        [InlineData("dupe-42", false)]
        public void PermissionSnapshotsPreserveExactDuplicantIdMatching(string overrideId, bool allowed)
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetDefaultPermission(group.Id, SuitPermission.Disallow);
            SuitNetworkManager.Instance.SetOverride(group.Id, overrideId, SuitPermission.Allow);
            SuitMarker marker = CreateMarker();
            marker.Lockers.Add(CreateLocker(group.Id, vacant: false, ready: true));
            Publish(marker);

            Assert.Equal(allowed, CanPickUp(marker.Cell, 42));
        }

        [Theory]
        [InlineData(true, true, false, true, "returned")]
        [InlineData(true, false, true, false, "dropped")]
        [InlineData(true, false, false, false, "blocked")]
        [InlineData(true, false, true, true, "blocked")]
        [InlineData(false, true, true, false, "blocked")]
        [InlineData(false, false, true, false, "blocked")]
        public void ReturnPathAndMarkerActionHonorGroupVacancyAndCheckpointMode(
            bool matchingGroup, bool vacant, bool allowDrops, bool vacancyRequired, string expected)
        {
            new SuitNetworksOptions { AllowDroppingGroupedSuits = allowDrops }.OnOptionsChanged();
            SuitNetwork source = SuitNetworkManager.Instance.Create("Pickup group");
            SuitNetwork other = SuitNetworkManager.Instance.Create("Other allowed group");
            var duplicant = CreateWearer(source.Id);
            SuitMarker marker = CreateMarker(vacancyRequired);
            SuitLocker locker = CreateLocker(matchingGroup ? source.Id : other.Id, vacant, ready: !vacant);
            marker.Lockers.Add(locker);
            Publish(marker);

            var path = ReturnPath(marker);
            bool traversalResult = true;
            bool continueVanilla = SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref traversalResult);
            Assert.Equal(expected != "blocked", continueVanilla);
            Assert.Equal(expected != "blocked", traversalResult);

            Assert.False(SuitMarkerReturnPatch.Prefix(new StubSuitReaction
            {
                Marker = marker,
                Duplicant = duplicant
            }));

            Equipment equipment = duplicant.GetComponent<MinionIdentity>().GetEquipment();
            Assert.Equal(expected == "returned", locker.ReturnedEquipment == equipment);
            if (expected != "returned")
                Assert.Equal(expected == "dropped", equipment.Suit.Unassigned);
            Assert.Equal(expected == "blocked" ? 1 : 0, duplicant.GetComponent<Navigator>().StopCalls);
            Assert.Equal(expected == "dropped" ? 1 : 0,
                equipment.Suit.GetComponent<Notifier>().Notifications.Count);
        }

        [Fact]
        public void LosingMatchingVacancyAfterPlanningKeepsTheWornSuit()
        {
            SuitNetwork source = SuitNetworkManager.Instance.Create("Surface");
            var duplicant = CreateWearer(source.Id);
            SuitMarker marker = CreateMarker(vacancyRequired: true);
            SuitLocker locker = CreateLocker(source.Id, vacant: true, ready: false);
            marker.Lockers.Add(locker);
            Publish(marker);
            var path = ReturnPath(marker);
            bool result = true;
            Assert.True(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));

            locker.Available = false;
            SuitMarkerReturnPatch.Prefix(new StubSuitReaction { Marker = marker, Duplicant = duplicant });

            Assert.Null(locker.ReturnedEquipment);
            Assert.False(duplicant.GetComponent<MinionIdentity>().GetEquipment().Suit.Unassigned);
            Assert.Equal(1, duplicant.GetComponent<Navigator>().StopCalls);
        }

        [Fact]
        public void WearingASuitDoesNotRequirePickupPermissionToContinueOutward()
        {
            SuitNetwork source = SuitNetworkManager.Instance.Create("Surface");
            CreateWearer(source.Id);
            SuitNetworkManager.Instance.SetDefaultPermission(source.Id, SuitPermission.Disallow);
            SuitMarker marker = CreateMarker();
            marker.Lockers.Add(CreateLocker(source.Id, vacant: false, ready: true));
            Publish(marker);
            Assert.False(CanPickUp(marker.Cell, 42));

            var path = ReturnPath(marker);
            path.cell = marker.Cell + 1;
            bool result = true;
            Assert.True(SuitReturnPathPatch.Prefix(ref path, marker.Cell, 42, ref result));
        }

        [Fact]
        public void ReturnChoresRejectWrongGroupsAndRecheckVacancyAtCompletion()
        {
            SuitNetwork source = SuitNetworkManager.Instance.Create("Pickup group");
            SuitNetwork other = SuitNetworkManager.Instance.Create("Other");
            var duplicant = CreateWearer(source.Id);
            var worker = duplicant.AddComponent<WorkerBase>();
            SuitLocker locker = CreateLocker(other.Id, vacant: true, ready: false);
            var workable = locker.gameObject.AddComponent<SuitLocker.ReturnSuitWorkable>();
            var urgent = new WorkChore<SuitLocker.ReturnSuitWorkable>();
            var idle = new WorkChore<SuitLocker.ReturnSuitWorkable>();
            SuitReturnChoreAccessPatch.Prefix(null, out bool created);
            SuitReturnChoreAccessPatch.Postfix(workable, created, urgent, idle);
            var context = new Chore.Precondition.Context
            {
                consumerState = new ConsumerState { equipment = duplicant.GetComponent<MinionIdentity>().GetEquipment() }
            };

            foreach (var chore in new[] { urgent, idle })
            {
                var precondition = Assert.Single(chore.Preconditions);
                Assert.False(precondition.Condition.fn(ref context, precondition.Data));
            }
            Assert.False(SuitReturnChoreCompletionPatch.Prefix(workable, worker));

            locker.GetComponent<SuitDockAssignment>().SetGroup(source.Id);
            var condition = Assert.Single(urgent.Preconditions);
            Assert.True(condition.Condition.fn(ref context, condition.Data));
            Assert.True(SuitReturnChoreCompletionPatch.Prefix(workable, worker));

            locker.Available = false;
            Assert.False(condition.Condition.fn(ref context, condition.Data));
            Assert.False(SuitReturnChoreCompletionPatch.Prefix(workable, worker));
            Assert.Equal(2, workable.CancelCalls);
            Assert.Equal(2, workable.CreateCalls);
        }

        private static bool CanPickUp(int cell, int duplicantId)
        {
            bool result = true;
            SuitMarkerPathAccessPatch.Postfix(cell, duplicantId, ref result);
            return result;
        }

        private static SuitMarker CreateMarker(bool vacancyRequired = false)
        {
            var marker = new SuitMarker { Cell = 100 };
            Grid.SetMarker(marker.Cell, Grid.SuitMarker.Flags.Operational |
                (vacancyRequired ? Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable : 0));
            return marker;
        }

        private static SuitLocker CreateLocker(string groupId, bool vacant, bool ready)
        {
            var go = new UnityEngine.GameObject();
            var locker = go.AddComponent<SuitLocker>();
            locker.Available = vacant;
            locker.UsableOutfit = ready ? new KPrefabID() : null;
            go.AddComponent<SuitDockAssignment>().SetGroup(groupId);
            return locker;
        }

        private static UnityEngine.GameObject CreateWearer(string groupId)
        {
            var go = new UnityEngine.GameObject();
            go.AddComponent<KPrefabID>().InstanceID = 42;
            go.AddComponent<SuitNetworkAssociation>().SetNetwork("Atmo", groupId);
            go.AddComponent<Navigator>();
            go.SetComponent(new SuitWearer.Instance());
            var suit = new Assignable();
            suit.gameObject.SetComponent(new Notifier());
            go.AddComponent<MinionIdentity>().Equipment = new Equipment { Target = go, Suit = suit };
            return go;
        }

        private static void Publish(SuitMarker marker, List<SuitLocker> lockers = null)
        {
            SuitMarkerDockRefreshPatch.Prefix(out bool state);
            try
            {
                SuitMarkerDockSnapshotPatch.Postfix(lockers ?? marker.Lockers, marker.Cell);
            }
            finally
            {
                SuitMarkerDockRefreshPatch.Finalizer(state);
            }
        }

        private static PathFinder.PotentialPath ReturnPath(SuitMarker marker) => new()
        {
            cell = marker.Cell - 1,
            flags = PathFinder.PotentialPath.Flags.PerformSuitChecks | marker.PathFlag
        };
    }
}
