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
        public void AtmoAndJetNetworksCanShareNamesWithoutSharingSettings()
        {
            SuitNetwork atmo = SuitNetworkManager.Instance.Create("Atmo", "Surface");
            SuitNetwork jet = SuitNetworkManager.Instance.Create("Jet", "Surface");

            Assert.NotEqual(atmo.Id, jet.Id);
            Assert.Equal("Surface", atmo.Name);
            Assert.Equal("Surface", jet.Name);
            Assert.Same(atmo, SuitNetworkManager.Instance.Get("Atmo", atmo.Id));
            Assert.Same(jet, SuitNetworkManager.Instance.Get("Jet", jet.Id));
            Assert.Null(SuitNetworkManager.Instance.Get("Atmo", jet.Id));
        }

        [Fact]
        public void CreateRenameDeleteAndLookupOperateOnTheSelectedSuitType()
        {
            SuitNetwork atmo = SuitNetworkManager.Instance.Create("Atmo", "  Surface  ");
            SuitNetwork jet = SuitNetworkManager.Instance.Create("Jet", "Surface");

            Assert.Equal("Surface", atmo.Name);
            Assert.Equal(SuitPermission.Allow, atmo.DefaultPermission);

            SuitNetworkManager.Instance.Rename("Atmo", atmo.Id, "  Expedition  ");
            Assert.Equal("Expedition", atmo.Name);
            Assert.Equal("Surface", jet.Name);

            SuitNetworkManager.Instance.Delete("Atmo", atmo.Id);
            Assert.Null(SuitNetworkManager.Instance.Get("Atmo", atmo.Id));
            Assert.Same(jet, SuitNetworkManager.Instance.Get("Jet", jet.Id));
            Assert.Empty(SuitNetworkManager.Instance.NetworksFor("Lead"));
        }

        [Fact]
        public void DefaultAndDuplicantOverridesAreUpdatedAndCleared()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Jet", "Flight");

            SuitNetworkManager.Instance.SetDefaultPermission("Jet", network.Id, SuitPermission.Disallow);
            Assert.False(network.IsAllowed("A"));

            SuitNetworkManager.Instance.SetOverride("Jet", network.Id, "A", SuitPermission.Allow);
            Assert.True(network.IsAllowed("A"));
            Assert.False(network.IsAllowed("B"));

            SuitNetworkManager.Instance.SetOverride("Jet", network.Id, "A", null);
            Assert.False(network.IsAllowed("A"));

            SuitNetworkManager.Instance.SetOverride("Missing", network.Id, "A", SuitPermission.Allow);
        }

        [Fact]
        public void SerializationRoundTripsNetworksAndKeepsTypeIsolation()
        {
            SuitNetwork atmo = SuitNetworkManager.Instance.Create("Atmo", "Hab");
            SuitNetwork jet = SuitNetworkManager.Instance.Create("Jet", "Hab");
            SuitNetworkManager.Instance.SetDefaultPermission("Jet", jet.Id, SuitPermission.Disallow);
            SuitNetworkManager.Instance.SetOverride("Jet", jet.Id, "42", SuitPermission.Allow);

            string json = SuitNetworkManager.Instance.Serialize();
            SuitNetworkManager.Clear();
            SuitNetworkManager.Instance.Deserialize(json);

            SuitNetwork restoredAtmo = SuitNetworkManager.Instance.Get("Atmo", atmo.Id);
            SuitNetwork restoredJet = SuitNetworkManager.Instance.Get("Jet", jet.Id);
            Assert.Equal("Hab", restoredAtmo.Name);
            Assert.Equal(SuitPermission.Allow, restoredAtmo.DefaultPermission);
            Assert.Equal(SuitPermission.Disallow, restoredJet.DefaultPermission);
            Assert.True(restoredJet.IsAllowed("42"));
            Assert.False(restoredJet.IsAllowed("other"));
        }

        [Fact]
        public void MalformedAndEmptySaveDataSafelyClearNetworks()
        {
            SuitNetworkManager.Instance.Create("Atmo", "Keep");
            SuitNetworkManager.Instance.Deserialize("{bad json");
            Assert.Empty(SuitNetworkManager.Instance.NetworksFor("Atmo"));

            SuitNetworkManager.Instance.Create("Jet", "Keep");
            SuitNetworkManager.Instance.Deserialize("");
            Assert.Empty(SuitNetworkManager.Instance.NetworksFor("Jet"));
        }

        [Fact]
        public void SuitNetworkWithNoNameGetsAStableDefaultName()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Create("Lead", " ");
            Assert.Equal("Suit Network", network.Name);
        }
    }

}
