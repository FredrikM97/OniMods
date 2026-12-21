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

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void UnassignedReturnDoesNotUseAssignedVacancyAtMixedCheckpoint(bool charged)
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Assigned");
            var duplicant = CreateWearer(null);
            SuitMarker marker = CreateMarker(vacancyRequired: true);
            marker.Lockers.Add(CreateLocker(group.Id, vacant: true, ready: false));
            SuitLocker unassigned = CreateLocker(null, vacant: true, ready: charged);
            unassigned.StoredOutfit = unassigned.UsableOutfit ?? new KPrefabID();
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

            unassigned.StoredOutfit = null;
            unassigned.UsableOutfit = null;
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
        [InlineData(true, true, true, true, true, true, "group")]
        [InlineData(true, true, false, false, true, true, "group")]
        [InlineData(true, false, true, true, true, true, "unassigned")]
        [InlineData(false, false, true, true, true, true, "unassigned")]
        [InlineData(true, false, true, false, true, true, "blocked")]
        [InlineData(false, false, false, false, true, true, "blocked")]
        [InlineData(true, false, false, false, true, true, "blocked")]
        [InlineData(true, false, true, true, false, true, "group")]
        [InlineData(true, false, false, false, false, true, "group")]
        [InlineData(true, false, true, true, false, false, "unassigned")]
        [InlineData(true, false, false, false, false, false, "blocked")]
        [InlineData(false, false, true, false, false, true, "unassigned")]
        public void PlannedPickupAndReturnUseTheSameGroupOrUnassignedFallback(
            bool matchingGroup, bool groupVacant, bool unassignedDock, bool unassignedVacant,
            bool vacancyRequired, bool allowDrops, string expected)
        {
            new SuitNetworksOptions { AllowDroppingGroupedSuits = allowDrops }.OnOptionsChanged();
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetwork other = SuitNetworkManager.Instance.Create("Other");
            SuitNetworkManager.Instance.SetDefaultPermission(group.Id, SuitPermission.Allow);
            SuitMarker source = CreateMarker();
            SuitLocker grouped = CreateLocker(group.Id, vacant: false, ready: true);
            grouped.SuitScore = 0.5f;
            SuitLocker unassigned = CreateLocker(null, vacant: false, ready: true);
            source.Lockers.Add(unassigned);
            source.Lockers.Add(grouped);
            Publish(source);
            var destination = new SuitMarker { Cell = 200 };
            Grid.SetMarker(destination.Cell, Grid.SuitMarker.Flags.Operational |
                (vacancyRequired ? Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable : 0));
            destination.Lockers.Add(CreateLocker(matchingGroup ? group.Id : other.Id,
                vacant: groupVacant, ready: !groupVacant));
            if (unassignedDock)
                destination.Lockers.Add(CreateLocker(null, vacant: unassignedVacant, ready: !unassignedVacant));
            Publish(destination);
            var nodes = new List<PathFinder.Path.Node>
            {
                new() { cell = source.Cell },
                new() { cell = source.Cell + 1 },
                new() { cell = destination.Cell },
                new() { cell = destination.Cell - 1 }
            };

            SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch();
            try
            {
                var pickup = new PathFinder.PotentialPath
                {
                    cell = source.Cell + 1,
                    flags = PathFinder.PotentialPath.Flags.PerformSuitChecks
                };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, pickup, source.Cell, NavType.Floor,
                    out var choices));
                pickup.flags |= source.PathFlag;
                SuitNetworkNavigation.AcceptRouteStep(pickup, choices);
                var approach = new PathFinder.PotentialPath
                {
                    cell = destination.Cell,
                    flags = pickup.flags
                };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, approach, pickup.cell, NavType.Floor,
                    out choices));
                SuitNetworkNavigation.AcceptRouteStep(approach, choices);
                Assert.Equal(expected != "blocked", SuitNetworkNavigation.CheckRouteStep(
                    42, ReturnPath(destination), destination.Cell, NavType.Floor, out _));
                SuitLocker selected = SuitNetworkRules.FindPickupLocker(source.Lockers, 42, source.Cell, nodes);
                Assert.Same(expected == "group" ? grouped : expected == "unassigned" ? unassigned : null, selected);
                nodes.RemoveAt(0);
                Assert.Same(selected, SuitNetworkRules.FindPickupLocker(source.Lockers, 42, source.Cell, nodes));
            }
            finally
            {
                SuitNetworkNavigation.EndRouteSearch(previous);
            }
        }

        [Fact]
        public async Task PlannedRoutesKeepBranchesSeparateWithoutUnityAccess()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetDefaultPermission(group.Id, SuitPermission.Allow);
            SuitMarker source = CreateMarker(vacancyRequired: true);
            source.Lockers.Add(CreateLocker(group.Id, vacant: false, ready: true));
            Publish(source);
            var destination = new SuitMarker { Cell = 200 };
            Grid.SetMarker(destination.Cell, Grid.SuitMarker.Flags.Operational);
            destination.Lockers.Add(CreateLocker(null, vacant: true, ready: false));
            Publish(destination);
            var matching = new SuitMarker { Cell = 300 };
            Grid.SetMarker(matching.Cell, Grid.SuitMarker.Flags.Operational |
                Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable);
            matching.Lockers.Add(CreateLocker(group.Id, vacant: true, ready: false));
            Publish(matching);

            await Task.Run(() =>
            {
                UnityEngine.GameObject.ForbidComponentAccess = true;
                SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch();
                try
                {
                    var pickup = new PathFinder.PotentialPath
                    {
                        cell = source.Cell + 1,
                        flags = PathFinder.PotentialPath.Flags.PerformSuitChecks
                    };
                    Assert.True(SuitNetworkNavigation.CheckRouteStep(42, pickup, source.Cell, NavType.Floor,
                        out var choices));
                    pickup.flags |= source.PathFlag;
                    SuitNetworkNavigation.AcceptRouteStep(pickup, choices);
                    var approach = new PathFinder.PotentialPath { cell = destination.Cell, flags = pickup.flags };
                    Assert.True(SuitNetworkNavigation.CheckRouteStep(42, approach, pickup.cell, NavType.Floor,
                        out var branch));
                    SuitNetworkNavigation.AcceptRouteStep(approach, branch);
                    Assert.False(SuitNetworkNavigation.CheckRouteStep(42, ReturnPath(destination),
                        destination.Cell, NavType.Floor, out _));

                    approach.cell = matching.Cell;
                    Assert.True(SuitNetworkNavigation.CheckRouteStep(42, approach, pickup.cell, NavType.Floor,
                        out branch));
                    SuitNetworkNavigation.AcceptRouteStep(approach, branch);
                    Assert.True(SuitNetworkNavigation.CheckRouteStep(42, ReturnPath(matching),
                        matching.Cell, NavType.Floor, out _));
                }
                finally
                {
                    SuitNetworkNavigation.EndRouteSearch(previous);
                    UnityEngine.GameObject.ForbidComponentAccess = false;
                }
                Assert.False(SuitNetworkNavigation.IsPlanningRoute);
            });
        }

        [Fact]
        public void CachedRouteValidationRetainsPickupGroupsAcrossNavTypeChanges()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkManager.Instance.SetDefaultPermission(group.Id, SuitPermission.Allow);
            SuitMarker source = CreateMarker();
            source.Lockers.Add(CreateLocker(group.Id, vacant: false, ready: true));
            Publish(source);
            var destination = new SuitMarker { Cell = 200 };
            Grid.SetMarker(destination.Cell, Grid.SuitMarker.Flags.Operational);
            destination.Lockers.Add(CreateLocker(null, vacant: true, ready: false));
            Publish(destination);

            SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch(sequential: true);
            try
            {
                var pickup = new PathFinder.PotentialPath
                {
                    cell = source.Cell + 1,
                    flags = PathFinder.PotentialPath.Flags.PerformSuitChecks
                };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, pickup, source.Cell, NavType.Floor,
                    out var choices));
                pickup.flags |= source.PathFlag;
                SuitNetworkNavigation.AcceptRouteStep(pickup, choices);
                var approach = new PathFinder.PotentialPath { cell = destination.Cell, flags = pickup.flags };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, approach, pickup.cell, NavType.Ladder,
                    out choices));
                SuitNetworkNavigation.AcceptRouteStep(approach, choices);
                Assert.False(SuitNetworkNavigation.CheckRouteStep(42, ReturnPath(destination),
                    destination.Cell, NavType.Ladder, out _));
            }
            finally
            {
                SuitNetworkNavigation.EndRouteSearch(previous);
            }
        }

        [Fact]
        public void RouteStepsReuseTheRecordedPickupAndIgnoreItWithoutASuit()
        {
            SuitNetwork group = SuitNetworkManager.Instance.Create("Surface");
            SuitNetworkNavigation.RecordPickup(42, "Atmo", group.Id);
            var suited = new PathFinder.PotentialPath
            {
                cell = 101,
                flags = PathFinder.PotentialPath.Flags.PerformSuitChecks |
                    PathFinder.PotentialPath.Flags.HasAtmoSuit
            };
            var unsuited = new PathFinder.PotentialPath
            {
                cell = 101,
                flags = PathFinder.PotentialPath.Flags.PerformSuitChecks
            };

            SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch();
            try
            {
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, suited, 100, NavType.Floor, out var first));
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, suited, 100, NavType.Floor, out var second));
                Assert.Same(first, second);
                Assert.Equal(group.Id, Assert.Single(first).GroupId);
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, unsuited, 100, NavType.Floor, out var none));
                Assert.Null(none);
            }
            finally
            {
                SuitNetworkNavigation.EndRouteSearch(previous);
            }
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void JetSuitCannotCrossGroupedAtmoCheckpoint(bool grouped, bool allowed)
        {
            SuitNetwork space = SuitNetworkManager.Instance.Create("Space");
            SuitNetworkManager.Instance.SetDefaultPermission(space.Id, SuitPermission.Allow);
            var jetMarker = new SuitMarker { Cell = 100, PathFlag = PathFinder.PotentialPath.Flags.HasJetPack };
            Grid.SetMarker(jetMarker.Cell, Grid.SuitMarker.Flags.Operational, jetMarker.PathFlag);
            SuitLocker jetLocker = CreateLocker(null, vacant: false, ready: true);
            jetLocker.GetComponent<SuitDockAssignment>().SetSuitType("Jet");
            jetMarker.Lockers.Add(jetLocker);
            Publish(jetMarker);
            var spaceMarker = new SuitMarker { Cell = 200 };
            Grid.SetMarker(spaceMarker.Cell, Grid.SuitMarker.Flags.Operational);
            spaceMarker.Lockers.Add(CreateLocker(grouped ? space.Id : null, vacant: false, ready: true));
            Publish(spaceMarker);

            SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch();
            try
            {
                var jet = new PathFinder.PotentialPath
                {
                    cell = spaceMarker.Cell + 1,
                    flags = PathFinder.PotentialPath.Flags.PerformSuitChecks | PathFinder.PotentialPath.Flags.HasJetPack
                };
                Assert.Equal(allowed, SuitNetworkNavigation.CheckRouteStep(42, jet, spaceMarker.Cell,
                    NavType.Floor, out _));
                var atmo = new PathFinder.PotentialPath
                {
                    cell = spaceMarker.Cell + 1,
                    flags = PathFinder.PotentialPath.Flags.PerformSuitChecks | PathFinder.PotentialPath.Flags.HasAtmoSuit
                };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, atmo, spaceMarker.Cell, NavType.Floor, out _));
            }
            finally
            {
                SuitNetworkNavigation.EndRouteSearch(previous);
            }

            var nodes = new List<PathFinder.Path.Node>
            {
                new() { cell = jetMarker.Cell },
                new() { cell = jetMarker.Cell + 1 },
                new() { cell = spaceMarker.Cell },
                new() { cell = spaceMarker.Cell + 1 }
            };
            Assert.Same(allowed ? jetLocker : null,
                SuitNetworkRules.FindPickupLocker(jetMarker.Lockers, 42, jetMarker.Cell, nodes));
        }

        [Theory]
        [InlineData("Atmo", "red", "space", false)]
        [InlineData("Atmo", "space", "space", true)]
        [InlineData("Atmo", null, "space", false)]
        [InlineData("Atmo", "red", "unassigned", false)]
        [InlineData("Atmo", null, "unassigned", true)]
        [InlineData("Jet", null, "unassigned", true)]
        [InlineData("Atmo", null, "none", false)]
        [InlineData("Atmo", "space", "none", false)]
        public void WornSuitOnlyCrossesCheckpointsThatCanTakeItBack(
            string suitType, string wornGroup, string checkpointDock, bool allowed)
        {
            SuitNetwork red = SuitNetworkManager.Instance.Create("Red");
            SuitNetwork space = SuitNetworkManager.Instance.Create("Space");
            SuitNetworkManager.Instance.SetDefaultPermission(red.Id, SuitPermission.Allow);
            SuitNetworkManager.Instance.SetDefaultPermission(space.Id, SuitPermission.Allow);
            string pickupGroup = wornGroup == "red" ? red.Id : wornGroup == "space" ? space.Id : null;
            var source = new SuitMarker
            {
                Cell = 100,
                PathFlag = suitType == "Jet"
                    ? PathFinder.PotentialPath.Flags.HasJetPack : PathFinder.PotentialPath.Flags.HasAtmoSuit
            };
            Grid.SetMarker(source.Cell, Grid.SuitMarker.Flags.Operational, source.PathFlag);
            SuitLocker pickupLocker = CreateLocker(pickupGroup, vacant: false, ready: true);
            pickupLocker.GetComponent<SuitDockAssignment>().SetSuitType(suitType);
            source.Lockers.Add(pickupLocker);
            Publish(source);
            var checkpoint = new SuitMarker { Cell = 200 };
            Grid.SetMarker(checkpoint.Cell, Grid.SuitMarker.Flags.Operational);
            if (checkpointDock != "none")
                checkpoint.Lockers.Add(CreateLocker(checkpointDock == "space" ? space.Id : null,
                    vacant: true, ready: false));
            Publish(checkpoint);

            SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch();
            try
            {
                var pickup = new PathFinder.PotentialPath
                {
                    cell = source.Cell + 1,
                    flags = PathFinder.PotentialPath.Flags.PerformSuitChecks
                };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, pickup, source.Cell, NavType.Floor,
                    out var choices));
                pickup.flags |= source.PathFlag;
                SuitNetworkNavigation.AcceptRouteStep(pickup, choices);
                var approach = new PathFinder.PotentialPath { cell = checkpoint.Cell, flags = pickup.flags };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, approach, pickup.cell, NavType.Floor,
                    out choices));
                SuitNetworkNavigation.AcceptRouteStep(approach, choices);
                var through = new PathFinder.PotentialPath { cell = checkpoint.Cell + 1, flags = pickup.flags };
                Assert.Equal(allowed, SuitNetworkNavigation.CheckRouteStep(42, through, checkpoint.Cell,
                    NavType.Floor, out _));
            }
            finally
            {
                SuitNetworkNavigation.EndRouteSearch(previous);
            }

            var nodes = new List<PathFinder.Path.Node>
            {
                new() { cell = source.Cell },
                new() { cell = source.Cell + 1 },
                new() { cell = checkpoint.Cell },
                new() { cell = checkpoint.Cell + 1 }
            };
            Assert.Same(allowed ? pickupLocker : null,
                SuitNetworkRules.FindPickupLocker(source.Lockers, 42, source.Cell, nodes));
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

        [Fact]
        public void GroupedSuitsAreNotCarriedIntoRocketsWithoutTheirDock()
        {
            SuitNetwork jet = SuitNetworkManager.Instance.Create("JetSuit");
            SuitNetwork space = SuitNetworkManager.Instance.Create("Space");
            SuitNetworkManager.Instance.SetDefaultPermission(jet.Id, SuitPermission.Allow);
            SuitMarker source = CreateMarker();
            source.Lockers.Add(CreateLocker(jet.Id, vacant: false, ready: true));
            Publish(source);
            var rocketMarker = new SuitMarker { Cell = 1100 };
            Grid.SetMarker(rocketMarker.Cell, Grid.SuitMarker.Flags.Operational);
            rocketMarker.Lockers.Add(CreateLocker(space.Id, vacant: true, ready: false));
            Publish(rocketMarker);
            Grid.WorldIdx = new byte[Grid.WidthInCells * 64];
            Array.Fill(Grid.WorldIdx, (byte)1, 1000, Grid.WorldIdx.Length - 1000);
            SuitNetworkNavigation.SetRocketInterior(1, true);
            Grid.WorldIdx = null;
            const int outsideDoor = 150, insideDoor = 1050;

            SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch();
            try
            {
                var pickup = new PathFinder.PotentialPath
                {
                    cell = source.Cell + 1,
                    flags = PathFinder.PotentialPath.Flags.PerformSuitChecks
                };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, pickup, source.Cell, NavType.Floor,
                    out var choices));
                pickup.flags |= source.PathFlag;
                SuitNetworkNavigation.AcceptRouteStep(pickup, choices);
                var approach = new PathFinder.PotentialPath { cell = outsideDoor, flags = pickup.flags };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, approach, pickup.cell, NavType.Floor,
                    out choices));
                SuitNetworkNavigation.AcceptRouteStep(approach, choices);
                var board = new PathFinder.PotentialPath { cell = insideDoor, flags = pickup.flags };
                Assert.False(SuitNetworkNavigation.CheckRouteStep(42, board, outsideDoor, NavType.Floor, out _));

                SuitNetworkNavigation.RecordPickup(7, "Atmo", space.Id);
                var leave = new PathFinder.PotentialPath { cell = outsideDoor, flags = pickup.flags };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(7, leave, insideDoor, NavType.Floor, out _));

                rocketMarker.Lockers.Add(CreateLocker(jet.Id, vacant: true, ready: false));
                Publish(rocketMarker);
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, board, outsideDoor, NavType.Floor, out _));
                SuitNetworkNavigation.RemoveMarker(rocketMarker.Cell);
                Assert.False(SuitNetworkNavigation.CheckRouteStep(42, board, outsideDoor, NavType.Floor, out _));
            }
            finally
            {
                SuitNetworkNavigation.EndRouteSearch(previous);
                SuitNetworkNavigation.SetRocketInterior(1, false);
                Grid.WorldIdx = null;
            }
        }

        [Fact]
        public void CheckpointFilteringKeepsBranchChoicesImmutableAndRefreshesBetweenSteps()
        {
            SuitNetwork first = SuitNetworkManager.Instance.Create("First");
            SuitNetwork second = SuitNetworkManager.Instance.Create("Second");
            SuitNetworkManager.Instance.SetDefaultPermission(first.Id, SuitPermission.Allow);
            SuitNetworkManager.Instance.SetDefaultPermission(second.Id, SuitPermission.Allow);
            SuitMarker source = CreateMarker();
            source.Lockers.Add(CreateLocker(first.Id, vacant: false, ready: true));
            source.Lockers.Add(CreateLocker(second.Id, vacant: false, ready: true));
            Publish(source);
            var checkpoint = new SuitMarker { Cell = 200 };
            Grid.SetMarker(checkpoint.Cell, Grid.SuitMarker.Flags.Operational);
            SuitLocker locker = CreateLocker(first.Id, vacant: true, ready: false);
            checkpoint.Lockers.Add(locker);
            Publish(checkpoint);

            SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch();
            try
            {
                var pickup = new PathFinder.PotentialPath
                {
                    cell = source.Cell + 1,
                    flags = PathFinder.PotentialPath.Flags.PerformSuitChecks
                };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, pickup, source.Cell, NavType.Floor,
                    out var original));
                var approach = new PathFinder.PotentialPath
                {
                    cell = checkpoint.Cell,
                    flags = pickup.flags | PathFinder.PotentialPath.Flags.HasAtmoSuit
                };
                SuitNetworkNavigation.AcceptRouteStep(approach, original);
                var through = new PathFinder.PotentialPath { cell = checkpoint.Cell + 1, flags = approach.flags };
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, through, checkpoint.Cell, NavType.Floor,
                    out var filtered));
                Assert.Equal(first.Id, Assert.Single(filtered).GroupId);

                locker.GetComponent<SuitDockAssignment>().SetGroup(second.Id);
                Publish(checkpoint);
                Assert.True(SuitNetworkNavigation.CheckRouteStep(42, through, checkpoint.Cell, NavType.Floor,
                    out filtered));
                Assert.Equal(second.Id, Assert.Single(filtered).GroupId);
                Assert.Equal(new[] { first.Id, second.Id }, Array.ConvertAll(original, choice => choice.GroupId));
            }
            finally
            {
                SuitNetworkNavigation.EndRouteSearch(previous);
            }
        }

        [Fact]
        public void KeepChoicesTestsEachChoiceOnceWhenSnapshotsChangeMidFilter()
        {
            var choices = new[]
            {
                new SuitNetworkNavigation.PickupChoice("Atmo", "a"),
                new SuitNetworkNavigation.PickupChoice("Atmo", "b"),
                new SuitNetworkNavigation.PickupChoice("Atmo", "c")
            };
            int calls = 0;
            // Rejects only the first call, as if a snapshot were republished right after it.
            var kept = SuitNetworkNavigation.KeepChoices(choices, 0, (_, _) => calls++ != 0);

            Assert.Equal(choices.Length, calls);
            Assert.Equal(new[] { "b", "c" }, Array.ConvertAll(kept, choice => choice.GroupId));

            calls = 0;
            // Accepts only the first call: the result must shrink to the single kept choice.
            kept = SuitNetworkNavigation.KeepChoices(choices, 0, (_, _) => calls++ == 0);
            Assert.Equal(choices.Length, calls);
            Assert.Equal(new[] { "a" }, Array.ConvertAll(kept, choice => choice.GroupId));

            Assert.Same(choices, SuitNetworkNavigation.KeepChoices(choices, 0, (_, _) => true));
            Assert.Empty(SuitNetworkNavigation.KeepChoices(choices, 0, (_, _) => false));
        }

        [Fact]
        public async Task RocketRouteChecksRemainSafeWhileDockAssignmentsChange()
        {
            SuitNetwork jet = SuitNetworkManager.Instance.Create("JetSuit");
            SuitNetwork space = SuitNetworkManager.Instance.Create("Space");
            SuitMarker source = CreateMarker();
            Publish(source);
            var rocketMarker = new SuitMarker { Cell = 1100 };
            Grid.SetMarker(rocketMarker.Cell, Grid.SuitMarker.Flags.Operational);
            rocketMarker.Lockers.Add(CreateLocker(space.Id, vacant: true, ready: false));
            Publish(rocketMarker);
            Grid.WorldIdx = new byte[Grid.WidthInCells * 64];
            Array.Fill(Grid.WorldIdx, (byte)1, 1000, Grid.WorldIdx.Length - 1000);
            SuitNetworkNavigation.SetRocketInterior(1, true);
            Grid.WorldIdx = null;
            SuitNetworkNavigation.RecordPickup(42, "Jet", jet.Id);
            var board = new PathFinder.PotentialPath
            {
                cell = 1050,
                flags = PathFinder.PotentialPath.Flags.PerformSuitChecks |
                    PathFinder.PotentialPath.Flags.HasJetPack
            };
            var workerStarted = new ManualResetEventSlim();

            Task worker = Task.Factory.StartNew(() =>
            {
                SuitNetworkNavigation.RouteSearch previous = SuitNetworkNavigation.BeginRouteSearch();
                try
                {
                    workerStarted.Set();
                    for (int i = 0; i < 50000; i++)
                        SuitNetworkNavigation.CheckRouteStep(42, board, 150, NavType.Floor, out _);
                }
                finally
                {
                    SuitNetworkNavigation.EndRouteSearch(previous);
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            try
            {
                Assert.True(workerStarted.Wait(TimeSpan.FromSeconds(5)));
                for (int i = 0; i < 256; i++)
                {
                    rocketMarker.Lockers.Clear();
                    rocketMarker.Lockers.Add(CreateLocker((i & 1) == 0 ? jet.Id : space.Id,
                        vacant: true, ready: false));
                    Publish(rocketMarker);
                    Thread.Yield();
                }
                await worker;
            }
            finally
            {
                SuitNetworkNavigation.SetRocketInterior(1, false);
                Grid.WorldIdx = null;
            }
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
