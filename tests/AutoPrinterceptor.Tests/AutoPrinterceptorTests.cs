using AutoPrinterceptor;
using UnityEngine;

public sealed class AutoPrinterceptorTests
{
    public AutoPrinterceptorTests()
    {
        Immigration.Instance = new Immigration { ImmigrantsAvailable = true };
        ImmigrantScreen.instance = new ImmigrantScreen();
        Game.Instance = new Game();
    }

    [Fact]
    public void OpenRewardScreenPausesAutomaticInterceptionUntilChoicesClose()
    {
        var (interceptor, headquarters, selectable) = CreateInterceptor();
        ImmigrantScreen.instance.Active = true;

        interceptor.Sim1000ms(1f);

        Assert.Equal(0, headquarters.InterceptCount);
        Assert.Contains("Paused while Printing Pod choices are open",
            selectable.CurrentStatus.Resolve("{State}", interceptor));

        ImmigrantScreen.instance.Active = false;
        interceptor.Sim1000ms(1f);

        Assert.Equal(1, headquarters.InterceptCount);
        Assert.True(headquarters.SuppressionObserved);
        Assert.False(AutoIntercept.SuppressDeselect);
    }

    private static (AutoIntercept, HijackedHeadquarters.Instance, KSelectable) CreateInterceptor()
    {
        var gameObject = new GameObject();
        KSelectable selectable = gameObject.AddComponent<KSelectable>();
        var headquarters = new HijackedHeadquarters.Instance();
        headquarters.sm.passcodeUnlocked.Value = true;
        headquarters.sm.interceptCharges.Value = 0;
        gameObject.Smi = headquarters;
        AutoIntercept interceptor = gameObject.AddComponent<AutoIntercept>();
        interceptor.TestPrefabInit();
        interceptor.TestSpawn();
        return (interceptor, headquarters, selectable);
    }
}
