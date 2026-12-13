using KMod;
using PeterHan.PLib.UI;

namespace ModMenuOverride
{
    public sealed class ModMenuTabsTests
    {
        [Fact]
        public void EnabledLocalModOverridesSubscribedModWithSameStaticId()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");

            Assert.True(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void EnabledDevModOverridesSubscribedMod()
        {
            Mod subscribed = Subscribed("Shared");
            Mod dev = Local("Shared");
            dev.IsDev = true;
            dev.IsLocal = false;

            Assert.True(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, dev }));
        }

        [Fact]
        public void StaticIdMatchingIsCaseInsensitive()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("shared");

            Assert.True(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void DisabledLocalModDoesNotOverrideSubscribedMod()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            local.enabled = false;

            Assert.False(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void LocalModNotEnabledForActiveDlcDoesNotOverride()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            local.EnabledForActiveDlc = false;

            Assert.False(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void DifferentStaticIdsDoNotOverride()
        {
            Mod subscribed = Subscribed("Subscribed");
            Mod local = Local("Local");

            Assert.False(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void EmptyStaticIdDoesNotOverride()
        {
            Mod subscribed = Subscribed("");
            Mod local = Local("");

            Assert.False(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void LocalPlatformIsRecognizedAsLocal()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            local.IsLocal = false;
            local.label.distribution_platform = Label.DistributionPlatform.Local;

            Assert.True(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void DevPlatformIsRecognizedAsLocal()
        {
            Mod subscribed = Subscribed("Shared");
            Mod dev = Local("Shared");
            dev.IsLocal = false;
            dev.label.distribution_platform = Label.DistributionPlatform.Dev;

            Assert.True(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, dev }));
        }

        [Theory]
        [InlineData(Label.DistributionPlatform.Steam)]
        [InlineData(Label.DistributionPlatform.Epic)]
        [InlineData(Label.DistributionPlatform.Rail)]
        public void DistributionPlatformsAreRecognizedAsSubscribed(
            Label.DistributionPlatform platform)
        {
            Mod subscribed = Subscribed("Shared");
            subscribed.is_subscribed = false;
            subscribed.label.distribution_platform = platform;
            Mod local = Local("Shared");

            Assert.True(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void SubscribedTabFiltersOutLocalMods()
        {
            Mod local = Local("Local");
            bool result = true;

            ModMenuTabs.FilterResult(local, ref result);

            Assert.False(result);
        }

        [Fact]
        public void SubscribedTabDoesNotShowLocalModMarkedAsSubscribed()
        {
            Mod local = Local("Local");
            local.is_subscribed = true;
            bool result = true;

            ModMenuTabs.FilterResult(local, ref result);

            Assert.False(result);
        }

        [Fact]
        public void LocalTabShowsLocalMod()
        {
            Mod local = Local("Local");
            ModMenuTabs.SetLocalTab(true);
            bool result = true;

            ModMenuTabs.FilterResult(local, ref result);

            Assert.True(result);
            ModMenuTabs.SetLocalTab(false);
        }

        [Fact]
        public void LocalTabDoesNotShowSubscribedMod()
        {
            Mod subscribed = Subscribed("Subscribed");
            ModMenuTabs.SetLocalTab(true);
            bool result = true;

            ModMenuTabs.FilterResult(subscribed, ref result);

            Assert.False(result);
            ModMenuTabs.SetLocalTab(false);
        }

        [Fact]
        public void SubscribedTabHidesSubscribedModOverriddenByLocal()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            Global.Instance = new Global
            {
                modManager = new Manager
                {
                    mods = new System.Collections.Generic.List<Mod> { subscribed, local }
                }
            };
            bool result = true;

            ModMenuTabs.FilterResult(subscribed, ref result);

            Assert.False(result);
        }

        [Fact]
        public void LocalOverrideGetsAVisibleHighlight()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            Global.Instance = new Global
            {
                modManager = new Manager
                {
                    mods = new System.Collections.Generic.List<Mod> { subscribed, local }
                }
            };

            System.Collections.Generic.List<ModMenuTabs.TitleChange> changes =
                ModMenuTabs.HighlightLocalOverrides();

            Assert.Equal("Shared [Local override]", local.title);
            ModMenuTabs.RestoreTitles(changes);
            Assert.Equal("Shared", local.title);
        }

        [Fact]
        public void HidingTabBackgroundKeepsTheButtonActive()
        {
            var button = new KButton
            {
                bgImage = new KImage()
            };

            ModMenuTabs.HideBackground(button, ModMenuTabs.Tab.Local);

            Assert.True(button.bgImage.enabled);
            Assert.True(button.bgImage.raycastTarget);
            Assert.Equal(UnityEngine.Color.clear, button.bgImage.color);
            Assert.NotNull(button.bgImage.sprite);
            Assert.True(button.bgImage.gameObject.activeSelf);
        }

        [Fact]
        public void SelectedTabUsesAVisibleBackground()
        {
            var button = new KButton
            {
                bgImage = new KImage()
            };

            ModMenuTabs.HideBackground(button, ModMenuTabs.Tab.Subscribed);

            Assert.Equal(UnityEngine.Color.blue, button.bgImage.color);
        }

        [Fact]
        public void TabTextDoesNotInterceptPointerClicks()
        {
            var text = new LocText();
            var go = new UnityEngine.GameObject
            {
                LocTextComponent = text,
                KButtonComponent = new KButton
                {
                    bgImage = new KImage()
                }
            };

            ModMenuTabs.ConfigureTab(go, ModMenuTabs.Tab.Local);

            Assert.False(text.raycastTarget);
        }

        [Fact]
        public void TabButtonUsesPlibOnClickCallback()
        {
            ModMenuTabs.SetLocalTab(false);
            PButton button = ModMenuTabs.CreateTab(
                new ModsScreen(), "LocalModsTab", "Local / Dev", "", ModMenuTabs.Tab.Local);

            Assert.NotNull(button.OnClick);
            button.OnClick(new UnityEngine.GameObject());

            Assert.True(ModMenuTabs.IsLocalTabSelected());
            ModMenuTabs.SetLocalTab(false);
        }

        [Fact]
        public void TabCallbacksSwitchTheFilteredMods()
        {
            Mod subscribed = Subscribed("Subscribed");
            Mod local = Local("Local");
            ModMenuTabs.SetLocalTab(false);
            PButton localButton = ModMenuTabs.CreateTab(
                new ModsScreen(), "LocalModsTab", "Local / Dev", "",
                ModMenuTabs.Tab.Local);
            PButton subscribedButton = ModMenuTabs.CreateTab(
                new ModsScreen(), "SubscribedModsTab", "Subscribed", "",
                ModMenuTabs.Tab.Subscribed);

            localButton.OnClick(new UnityEngine.GameObject());
            bool localResult = true;
            bool subscribedResult = true;
            ModMenuTabs.FilterResult(local, ref localResult);
            ModMenuTabs.FilterResult(subscribed, ref subscribedResult);
            Assert.True(localResult);
            Assert.False(subscribedResult);

            subscribedButton.OnClick(new UnityEngine.GameObject());
            localResult = true;
            subscribedResult = true;
            ModMenuTabs.FilterResult(local, ref localResult);
            ModMenuTabs.FilterResult(subscribed, ref subscribedResult);
            Assert.False(localResult);
            Assert.True(subscribedResult);

            ModMenuTabs.SetLocalTab(false);
        }

        [Fact]
        public void DisabledLocalCopyGetsASubscribedCopyHighlight()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            local.enabled = false;
            Global.Instance = new Global
            {
                modManager = new Manager
                {
                    mods = new System.Collections.Generic.List<Mod> { subscribed, local }
                }
            };

            System.Collections.Generic.List<ModMenuTabs.TitleChange> changes =
                ModMenuTabs.HighlightLocalOverrides();

            Assert.Equal("Shared [Subscribed copy]", local.title);
            ModMenuTabs.RestoreTitles(changes);
        }

        private static Mod Subscribed(string staticId)
        {
            return new Mod
            {
                staticID = staticId,
                title = staticId,
                enabled = true,
                is_subscribed = true,
                label = new Label
                {
                    distribution_platform = Label.DistributionPlatform.Steam
                }
            };
        }

        private static Mod Local(string staticId)
        {
            return new Mod
            {
                staticID = staticId,
                title = staticId,
                enabled = true,
                IsLocal = true,
                label = new Label
                {
                    distribution_platform = Label.DistributionPlatform.Local
                }
            };
        }
    }
}
