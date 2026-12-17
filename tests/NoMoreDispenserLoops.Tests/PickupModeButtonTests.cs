public sealed class PickupModeButtonTests : RegistryTest
{
    [Fact]
    public void ActionButtonCyclesThroughAllPickupModes()
    {
        var (component, _) = Dispenser(1, 20, 4);

        KIconButtonMenu.ButtonInfo button = GetButton(component);
        Assert.Equal("action_building_disabled", button.iconName);
        Assert.Equal("Prevent Pickup", button.text);
        AssertTooltipHasTwoNaturalLines(button);
        button.onClick();
        Assert.True(component.GetCheckboxValue());
        Assert.False(component.AllowHigherPriority);

        button = GetButton(component);
        Assert.Equal("Allow Higher", button.text);
        AssertTooltipHasTwoNaturalLines(button);
        button.onClick();
        Assert.True(component.GetCheckboxValue());
        Assert.True(component.AllowHigherPriority);

        button = GetButton(component);
        Assert.Equal("Allow All Pickup", button.text);
        AssertTooltipHasTwoNaturalLines(button);
        Assert.Contains("strictly higher building priority", button.tooltipText);
        button.onClick();
        Assert.False(component.GetCheckboxValue());
        Assert.False(component.AllowHigherPriority);

        Assert.Equal("Prevent Pickup", GetButton(component).text);
    }

    [Fact]
    public void RefillSourceButtonTogglesDebrisOnly()
    {
        var (component, _) = Dispenser(1, 20, 4);

        KIconButtonMenu.ButtonInfo button = GetButton(component, "action_empty_contents");
        Assert.Equal("Debris Only", button.text);
        AssertTooltipHasTwoNaturalLines(button);
        button.onClick();
        Assert.True(component.DebrisOnly);

        button = GetButton(component, "action_empty_contents");
        Assert.Equal("Allow Stored Items", button.text);
        AssertTooltipHasTwoNaturalLines(button);
        button.onClick();
        Assert.False(component.DebrisOnly);
    }

    private static void AssertTooltipHasTwoNaturalLines(KIconButtonMenu.ButtonInfo button)
    {
        Assert.Equal(2, button.tooltipText.Split('\n').Length);
        Assert.DoesNotContain("Current:", button.tooltipText);
        Assert.DoesNotContain("Click:", button.tooltipText);
        Assert.DoesNotContain(";", button.tooltipText);
    }

    private static KIconButtonMenu.ButtonInfo GetButton(NoMoreDispenserLoopsComponent component,
        string iconName = "action_building_disabled")
    {
        Game.Instance.userMenu.Buttons.Clear();
        component.Trigger(493375141);
        Assert.Equal(2, Game.Instance.userMenu.Buttons.Count);
        return Assert.Single(Game.Instance.userMenu.Buttons, button => button.iconName == iconName);
    }

    private static (NoMoreDispenserLoopsComponent Component, UnityEngine.GameObject Object) Dispenser(
        int id, int cell, int priority, bool exclude = false, bool allowHigher = false)
    {
        var go = new UnityEngine.GameObject
        {
            Cell = cell,
            Storage = new Storage { Id = id },
            Dispenser = new ObjectDispenser { dropOffset = new CellOffset { Value = 1 } },
            Rotatable = new Rotatable(),
            Prioritizable = new Prioritizable { Priority = new PrioritySetting { Value = priority } }
        };
        var component = new NoMoreDispenserLoopsComponent { gameObject = go };
        component.SetCheckboxValue(exclude);
        component.SetAllowHigherPriority(allowHigher);
        component.TestPrefabInit();
        component.TestSpawn();
        return (component, go);
    }
}
