using KMod;
using PeterHan.PLib.UI;

namespace ModMenuOverride
{
    public sealed class ModMenuTabsTests
    {
        public ModMenuTabsTests()
        {
            Global.Instance = null;
            HarmonyLib.Harmony.PatchesApplied = false;
            ModMenuTabs.SetLocalTab(false);
            Manager.Dialogs.Clear();
            UnityEngine.Debug.Warnings.Clear();
            UnityEngine.Debug.Errors.Clear();
            App.instance = new App();
            LoadOrderWarning.Check(null, null);
        }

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
            local.EnabledForActiveDlc = false;

            Assert.False(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
        }

        [Fact]
        public void LegacyEnabledFlagDoesNotControlOverrides()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            local.enabled = false;

            Assert.True(ModMenuTabs.IsOverriddenByLocal(subscribed, new[] { subscribed, local }));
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

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SubscribedTabKeepsOverriddenCopyWithoutBypassingGameFilters(bool visible)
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
            HarmonyLib.Harmony.PatchesApplied = true;
            bool result = visible;

            ModMenuTabs.FilterResult(subscribed, ref result);

            Assert.Equal(visible, result);
            Assert.False(subscribed.IsEnabledForActiveDlc());
        }

        [Theory]
        [InlineData(true, true, false, "Overridden by Local / Dev", "Local / Dev selected")]
        [InlineData(true, false, false, "Overridden by Local / Dev", "Local / Dev selected")]
        [InlineData(false, true, false, "Subscribed selected", "Disabled; Subscribed selected")]
        [InlineData(false, false, false, "Disabled", "Disabled")]
        [InlineData(true, true, true, "Overridden by Local / Dev", "Local / Dev selected")]
        public void BothCopiesShowStatusInTooltipsWithoutTitleSuffixes(bool localEnabled,
            bool subscribedEnabled, bool dev, string subscribedStatus, string localStatus)
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            local.IsDev = dev;
            local.IsLocal = !dev;
            local.label.distribution_platform = dev
                ? Label.DistributionPlatform.Dev
                : Label.DistributionPlatform.Local;
            subscribed.description = "Subscribed description";
            local.description = "Local description";
            local.EnabledForActiveDlc = localEnabled;
            subscribed.EnabledForActiveDlc = subscribedEnabled;
            Global.Instance = new Global
            {
                modManager = new Manager
                {
                    mods = new System.Collections.Generic.List<Mod> { subscribed, local }
                }
            };
            HarmonyLib.Harmony.PatchesApplied = true;
            var screen = new ModsScreen();

            ModMenuTabs.RefreshDisplay(screen);

            HierarchyReferences subscribedRow = Assert.Single(screen.DisplayedRows);
            Assert.Equal("Shared", subscribedRow.GetReference<LocText>("Title").text);
            Assert.Equal(TMPro.FontStyles.Bold |
                (localEnabled ? TMPro.FontStyles.Strikethrough : TMPro.FontStyles.Normal),
                subscribedRow.GetReference<LocText>("Title").fontStyle);
            ToolTip subscribedTooltip = subscribedRow.GetReference<ToolTip>("Description");
            Assert.Equal(2, subscribedTooltip.multiStringCount);
            Assert.Equal("Subscribed description", subscribedTooltip.GetMultiString(0));
            Assert.Equal(subscribedStatus, subscribedTooltip.GetMultiString(1));

            ModMenuTabs.SetLocalTab(true);
            ModMenuTabs.RefreshDisplay(screen);

            HierarchyReferences localRow = Assert.Single(screen.DisplayedRows);
            Assert.Equal("Shared", localRow.GetReference<LocText>("Title").text);
            Assert.Equal(TMPro.FontStyles.Bold, localRow.GetReference<LocText>("Title").fontStyle);
            ToolTip localTooltip = localRow.GetReference<ToolTip>("Description");
            Assert.Equal(2, localTooltip.multiStringCount);
            Assert.Equal("Local description", localTooltip.GetMultiString(0));
            Assert.Equal(localStatus, localTooltip.GetMultiString(1));
            Assert.Equal(subscribedEnabled, subscribed.EnabledForActiveDlc);
            Assert.Equal(localEnabled, local.EnabledForActiveDlc);
            Assert.Equal("Shared", subscribed.title);
            Assert.Equal("Shared", local.title);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Requires an unavailable DLC.")]
        public void OverrideMarkerPreservesRenderedTitleAndCompatibilityTooltip(string description)
        {
            Mod subscribed = Subscribed("Shared");
            subscribed.title = "MOD.TITLE.KEY";
            Mod local = Local("Shared");
            Global.Instance = new Global
            {
                modManager = new Manager { mods = new List<Mod> { local, subscribed } }
            };
            var row = new UnityEngine.GameObject();
            var references = row.AddComponent<HierarchyReferences>();
            var title = new LocText
            {
                text = "Translated <i>mod</i> (incompatible)",
                fontStyle = TMPro.FontStyles.Bold
            };
            var tooltip = new ToolTip { toolTip = description };
            var warningStyle = new TextStyleSetting();
            tooltip.AddMultiStringTooltip("Compatibility details", warningStyle);
            references.References["Title"] = title;
            references.References["Description"] = tooltip;

            ModMenuTabs.HighlightOverrides(new[]
            {
                new ModsScreen.DisplayedMod { mod_index = 1, rect_transform = row.transform }
            });

            Assert.Equal("Translated <i>mod</i> (incompatible)", title.text);
            Assert.Equal(TMPro.FontStyles.Bold | TMPro.FontStyles.Strikethrough, title.fontStyle);
            Assert.Equal(3, tooltip.multiStringCount);
            Assert.Equal(description, tooltip.GetMultiString(0));
            Assert.Equal("Compatibility details", tooltip.GetMultiString(1));
            Assert.Same(warningStyle, tooltip.GetStyleSetting(1));
            Assert.Equal("Overridden by Local / Dev", tooltip.GetMultiString(2));
            Assert.Equal("MOD.TITLE.KEY", subscribed.title);
        }

        [Fact]
        public void InactiveTabHasASolidClickableBackground()
        {
            KButton button = TabButton();

            ModMenuTabs.ConfigureBackground(button, ModMenuTabs.Tab.Local);

            Assert.True(button.bgImage.enabled);
            Assert.True(button.bgImage.raycastTarget);
            Assert.Equal(PUITuning.Colors.ButtonBlueStyle.inactiveColor, button.bgImage.color);
            Assert.NotEqual(UnityEngine.Color.clear, button.bgImage.color);
            Assert.Null(button.bgImage.sprite);
            Assert.True(button.bgImage.gameObject.activeSelf);
        }

        [Fact]
        public void SelectedTabStaysHighlightedOnHoverAndPress()
        {
            KButton button = TabButton();

            ModMenuTabs.ConfigureBackground(button, ModMenuTabs.Tab.Subscribed);

            Assert.Equal(PUITuning.Colors.SelectionBackground, button.bgImage.color);
            button.bgImage.ColorState = KImage.ColorSelector.Hover;
            Assert.Equal(PUITuning.Colors.SelectionBackground, button.bgImage.color);
            button.bgImage.ColorState = KImage.ColorSelector.Active;
            Assert.Equal(PUITuning.Colors.SelectionBackground, button.bgImage.color);
        }

        [Fact]
        public void TabTextDoesNotInterceptPointerClicks()
        {
            GameObject go = TabButton().gameObject;
            LocText text = new GameObject("Text") { Parent = go }.AddComponent<LocText>();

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
        public void TabRowProvidesInputComponentsInsideUnraycastableScrollContent()
        {
            var content = new UnityEngine.GameObject();
            content.AddComponent<UnityEngine.Canvas>();
            var screen = new ModsScreen { entryParent = content.transform };
            Mod local = Local("Local");
            Global.Instance = new Global
            {
                modManager = new Manager { mods = new List<Mod> { local } }
            };

            ModMenuTabs.EnsureTabs(screen);

            var host = Assert.Single(content.transform.Children).gameObject;
            Assert.NotNull(host.GetComponent<UnityEngine.Canvas>());
            Assert.NotNull(host.GetComponent<UnityEngine.UI.GraphicRaycaster>());
            Assert.Null(content.GetComponent<UnityEngine.UI.GraphicRaycaster>());
            Assert.Equal(2, host.transform.Children.Count);

            host.transform.Children[1].gameObject.GetComponent<KButton>().onClick();
            Assert.True(ModMenuTabs.IsLocalTabSelected());
            Assert.Equal(new[] { local }, screen.DisplayedMods);

            ModMenuTabs.EnsureTabs(screen);
            Assert.Same(host, Assert.Single(content.transform.Children).gameObject);
            host.transform.Children[0].gameObject.GetComponent<KButton>().onClick();
            Assert.False(ModMenuTabs.IsLocalTabSelected());
            Assert.Empty(screen.DisplayedMods);
        }

        [Fact]
        public void TabCallbacksSwitchTheFilteredMods()
        {
            Mod subscribed = Subscribed("Subscribed");
            Mod local = Local("Local");
            local.EnabledForActiveDlc = false;
            Global.Instance = new Global
            {
                modManager = new Manager
                {
                    mods = new List<Mod> { subscribed, local }
                }
            };
            var screen = new ModsScreen();
            ModMenuTabs.SetLocalTab(false);
            PButton localButton = ModMenuTabs.CreateTab(
                screen, "LocalModsTab", "Local / Dev", "",
                ModMenuTabs.Tab.Local);
            PButton subscribedButton = ModMenuTabs.CreateTab(
                screen, "SubscribedModsTab", "Subscribed", "",
                ModMenuTabs.Tab.Subscribed);
            UnityEngine.GameObject localGo = localButton.Build();
            UnityEngine.GameObject subscribedGo = subscribedButton.Build();

            localGo.GetComponent<KButton>().onClick();
            bool localResult = true;
            bool subscribedResult = true;
            ModMenuTabs.FilterResult(local, ref localResult);
            ModMenuTabs.FilterResult(subscribed, ref subscribedResult);
            Assert.True(localResult);
            Assert.False(subscribedResult);
            Assert.Equal(new[] { local }, screen.DisplayedMods);
            Assert.Equal(1, screen.BuildCount);
            Assert.True(screen.AnyDisplayedModDisabled);
            Assert.Equal(PUITuning.Colors.SelectionBackground, localGo.GetComponent<KButton>().bgImage.color);
            Assert.Equal(PUITuning.Colors.SelectionForeground, localGo.GetComponentInChildren<LocText>().color);
            Assert.Equal(PUITuning.Colors.ButtonBlueStyle.inactiveColor,
                subscribedGo.GetComponent<KButton>().bgImage.color);
            localGo.GetComponent<KButton>().onClick();
            Assert.Equal(1, screen.BuildCount);

            subscribedGo.GetComponent<KButton>().onClick();
            localResult = true;
            subscribedResult = true;
            ModMenuTabs.FilterResult(local, ref localResult);
            ModMenuTabs.FilterResult(subscribed, ref subscribedResult);
            Assert.False(localResult);
            Assert.True(subscribedResult);
            Assert.Equal(new[] { subscribed }, screen.DisplayedMods);
            Assert.Equal(2, screen.BuildCount);
            Assert.False(screen.AnyDisplayedModDisabled);
            Assert.Equal(2, screen.ToggleAllUpdateCount);
            Assert.Equal(PUITuning.Colors.SelectionBackground,
                subscribedGo.GetComponent<KButton>().bgImage.color);
            Assert.Equal(PUITuning.Colors.ButtonBlueStyle.inactiveColor,
                localGo.GetComponent<KButton>().bgImage.color);

            ModMenuTabs.SetLocalTab(false);
        }

        [Fact]
        public void DisablingLocalCopyRemovesStrikethroughAndUpdatesTooltips()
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
            HarmonyLib.Harmony.PatchesApplied = true;
            var screen = new ModsScreen();

            ModMenuTabs.RefreshDisplay(screen);
            ModMenuTabs.RefreshDisplay(screen);

            HierarchyReferences subscribedRow = Assert.Single(screen.DisplayedRows);
            Assert.Equal(TMPro.FontStyles.Bold | TMPro.FontStyles.Strikethrough,
                subscribedRow.GetReference<LocText>("Title").fontStyle);
            ToolTip subscribedTooltip = subscribedRow.GetReference<ToolTip>("Description");
            Assert.Equal(2, subscribedTooltip.multiStringCount);
            Assert.Equal("Overridden by Local / Dev", subscribedTooltip.GetMultiString(1));
            local.EnabledForActiveDlc = false;

            ToggleModPatch.Postfix(screen);

            subscribedRow = Assert.Single(screen.DisplayedRows);
            Assert.Equal(TMPro.FontStyles.Bold, subscribedRow.GetReference<LocText>("Title").fontStyle);
            Assert.Equal("Subscribed selected",
                subscribedRow.GetReference<ToolTip>("Description").GetMultiString(1));

            ModMenuTabs.SetLocalTab(true);
            ModMenuTabs.RefreshDisplay(screen);

            HierarchyReferences localRow = Assert.Single(screen.DisplayedRows);
            Assert.Equal(TMPro.FontStyles.Bold, localRow.GetReference<LocText>("Title").fontStyle);
            Assert.Equal("Disabled; Subscribed selected",
                localRow.GetReference<ToolTip>("Description").GetMultiString(1));
        }

        [Theory]
        [InlineData("Different")]
        [InlineData("")]
        [InlineData(null)]
        public void UnmatchedOrEmptyStaticIdsDoNotGetOverrideMarkers(string localId)
        {
            Mod subscribed = Subscribed(string.IsNullOrEmpty(localId) ? localId : "Subscribed");
            Mod local = Local(localId);
            subscribed.description = "Subscribed description";
            local.description = "Local description";
            Global.Instance = new Global
            {
                modManager = new Manager { mods = new List<Mod> { subscribed, local } }
            };
            var screen = new ModsScreen();

            ModMenuTabs.RefreshDisplay(screen);

            HierarchyReferences subscribedRow = Assert.Single(screen.DisplayedRows);
            Assert.Equal(subscribed.title, subscribedRow.GetReference<LocText>("Title").text);
            Assert.Equal(TMPro.FontStyles.Bold, subscribedRow.GetReference<LocText>("Title").fontStyle);
            ToolTip subscribedTooltip = subscribedRow.GetReference<ToolTip>("Description");
            Assert.Equal(1, subscribedTooltip.multiStringCount);
            Assert.Equal(subscribed.description, subscribedTooltip.GetMultiString(0));

            ModMenuTabs.SetLocalTab(true);
            ModMenuTabs.RefreshDisplay(screen);

            HierarchyReferences localRow = Assert.Single(screen.DisplayedRows);
            Assert.Equal(local.title, localRow.GetReference<LocText>("Title").text);
            Assert.Equal(TMPro.FontStyles.Bold, localRow.GetReference<LocText>("Title").fontStyle);
            ToolTip localTooltip = localRow.GetReference<ToolTip>("Description");
            Assert.Equal(1, localTooltip.multiStringCount);
            Assert.Equal(local.description, localTooltip.GetMultiString(0));
            Assert.Equal(subscribed.staticID, subscribed.title);
            Assert.Equal(local.staticID, local.title);
        }

        [Fact]
        public void TogglingLocalCopyRefreshesTheListAndBulkAction()
        {
            Mod local = Local("Local");
            Global.Instance = new Global
            {
                modManager = new Manager { mods = new List<Mod> { local } }
            };
            ModMenuTabs.SetLocalTab(true);
            var screen = new ModsScreen();
            local.EnabledForActiveDlc = false;

            ToggleModPatch.Postfix(screen);

            Assert.Equal(new[] { local }, screen.DisplayedMods);
            Assert.Equal(1, screen.BuildCount);
            Assert.True(screen.AnyDisplayedModDisabled);
        }

        [Fact]
        public void InstallingPatchesDuringStartupSkipsSubscribedContentWithoutLoadErrors()
        {
            Mod owner = Local("ModMenuOverride");
            owner.OnLoad = () => new ModEntry { mod = owner }.OnLoad(new HarmonyLib.Harmony());
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            local.enabled = false;
            var mods = new List<Mod> { owner, subscribed, local };
            var manager = new Manager { mods = mods };
            Global.Instance = new Global { modManager = manager };

            manager.Load(Content.DLL);
            manager.Load(Content.Strings);

            Assert.Equal((Content)0, subscribed.loaded_content);
            Assert.Equal(Content.DLL | Content.Strings, local.loaded_content);
            Assert.Empty(manager.LoadErrors);
            Assert.Same(mods, manager.mods);
            Assert.True(subscribed.EnabledForActiveDlc);
        }

        [Fact]
        public void DisablingLocalCopyRestoresSubscribedEnabledStateWithoutChangingPreferences()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            Global.Instance = new Global
            {
                modManager = new Manager { mods = new List<Mod> { subscribed, local } }
            };
            HarmonyLib.Harmony.PatchesApplied = true;

            Assert.False(subscribed.IsEnabledForActiveDlc());
            Assert.True(subscribed.EnabledForActiveDlc);
            local.EnabledForActiveDlc = false;
            Assert.True(subscribed.IsEnabledForActiveDlc());
            subscribed.EnabledForActiveDlc = false;
            Assert.False(subscribed.IsEnabledForActiveDlc());
        }

        [Fact]
        public void ModListChangesInPlaceRebuildTheCopyIndex()
        {
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");
            var mods = new List<Mod> { subscribed, local };
            Global.Instance = new Global { modManager = new Manager { mods = mods } };
            HarmonyLib.Harmony.PatchesApplied = true;

            Assert.False(subscribed.IsEnabledForActiveDlc());
            // Like Manager.Unsubscribe/Update: mutate the same list, then call Update(object).
            mods.Remove(local);
            ModListChangedPatch.Prefix();
            Assert.True(subscribed.IsEnabledForActiveDlc());

            Mod replacement = Local("Shared");
            mods.Add(replacement);
            ModListChangedPatch.Prefix();
            Assert.False(subscribed.IsEnabledForActiveDlc());
        }

        [Fact]
        public void LateStartupWarnsAndCanSaveTheCorrectOrderBeforeRestarting()
        {
            Mod subscribed = Subscribed("Shared");
            Mod owner = Local("ModMenuOverride");
            owner.OnLoad = () => new ModEntry { mod = owner }.OnLoad(new HarmonyLib.Harmony());
            Mod local = Local("Shared");
            var manager = new Manager { mods = new List<Mod> { subscribed, owner, local } };
            Global.Instance = new Global { modManager = manager };

            manager.Load(Content.DLL);
            LoadOrderWarning.Show(new UnityEngine.GameObject());
            LoadOrderWarning.Show(new UnityEngine.GameObject());

            var warning = Assert.Single(Manager.Dialogs);
            Assert.Contains("Shared", warning.Text);
            Assert.Single(UnityEngine.Debug.Warnings);
            warning.Confirm();
            Assert.Equal(new[] { owner, subscribed, local }, manager.SavedOrder);
            Assert.Equal(1, App.instance.RestartCount);
        }

        [Fact]
        public void FailedOrderSaveShowsAnErrorAndDoesNotRestart()
        {
            Mod subscribed = Subscribed("Shared");
            subscribed.loaded_content = Content.DLL;
            Mod owner = Local("ModMenuOverride");
            Mod local = Local("Shared");
            var manager = new Manager
            {
                mods = new List<Mod> { subscribed, owner, local },
                SaveSucceeds = false
            };
            Global.Instance = new Global { modManager = manager };
            LoadOrderWarning.Check(owner, manager.mods);
            LoadOrderWarning.Show(new UnityEngine.GameObject());

            Manager.Dialogs[0].Confirm();

            Assert.Equal(0, App.instance.RestartCount);
            Assert.Single(UnityEngine.Debug.Errors);
            Assert.Contains("Could not save", Manager.Dialogs[1].Text);
        }

        [Fact]
        public void CorrectLoadOrderDoesNotShowAWarning()
        {
            Mod owner = Local("ModMenuOverride");
            Mod subscribed = Subscribed("Shared");
            Mod local = Local("Shared");

            LoadOrderWarning.Check(owner, new[] { owner, subscribed, local });
            LoadOrderWarning.Show(new UnityEngine.GameObject());

            Assert.Empty(Manager.Dialogs);
            Assert.Empty(UnityEngine.Debug.Warnings);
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

        private static KButton TabButton()
        {
            var go = new GameObject("Tab");
            KButton button = go.AddComponent<KButton>();
            button.bgImage = go.AddComponent<KImage>();
            return button;
        }
    }
}
