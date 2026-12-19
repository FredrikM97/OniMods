using WhichPlantDied;
using UnityEngine;

public sealed class PlantDeathNotificationTests : IDisposable
{
    private readonly CameraController camera = new();
    private readonly ClusterManager cluster = new();

    public PlantDeathNotificationTests()
    {
        CameraController.Instance = camera;
        ClusterManager.Instance = cluster;
        cluster.Worlds.Add(2, new object());
        Array.Fill(Grid.WorldIdx, (byte)2);
        Debug.Warnings.Clear();
    }

    public void Dispose()
    {
        CameraController.Instance = null;
        ClusterManager.Instance = null;
        Debug.Warnings.Clear();
    }

    [Fact]
    public void ClickUsesCapturedPositionAndWorldWithoutThePlantsTransform()
    {
        var position = new Vector3(12.5f, 4.5f, 0f);
        var plant = CreatePlant(12);
        plant.transform.position = position;
        var notification = PlantNotification();
        camera.OrthographicSize = 23f;

        plant.AddOrGet<Notifier>().Add(notification);
        plant.transform.position = new Vector3(99f, 99f, 0f);
        Grid.WorldIdx[12] = 3;
        notification.customClickCallback(notification.customClickData);

        Assert.Equal(2, camera.WorldId);
        Assert.Equal(position, camera.Position);
        Assert.Equal(23f, camera.OrthographicSize);
        Assert.Equal(1, camera.WorldSwitches);
        Assert.Equal(0, camera.Pans);
        Assert.Empty(Debug.Warnings);
    }

    [Fact]
    public void ExistingCallbackReceivesItsOriginalDataBeforeNavigation()
    {
        var data = new object();
        int calls = 0;
        var notification = PlantNotification();
        notification.customClickData = data;
        notification.customClickCallback = received =>
        {
            Assert.Same(data, received);
            Assert.Null(camera.WorldId);
            calls++;
        };

        CreatePlant(12).AddOrGet<Notifier>().Add(notification);
        Assert.Same(data, notification.customClickData);
        notification.customClickCallback(notification.customClickData);

        Assert.Equal(1, calls);
        Assert.Equal(2, camera.WorldId);
    }

    [Fact]
    public void CurrentWorldUsesPanWithoutChangingZoom()
    {
        cluster.activeWorldId = 2;
        camera.OrthographicSize = 23f;
        var plant = CreatePlant(12);
        plant.transform.position = new Vector3(12.5f, 4.5f, 0f);
        var notification = PlantNotification();

        plant.AddOrGet<Notifier>().Add(notification);
        notification.customClickCallback(notification.customClickData);

        Assert.Equal(plant.transform.position, camera.Position);
        Assert.Equal(23f, camera.OrthographicSize);
        Assert.Equal(1, camera.Pans);
        Assert.Equal(0, camera.WorldSwitches);
    }

    [Fact]
    public void SameTitleNotificationsKeepIndependentLocationsAndCallbackData()
    {
        cluster.Worlds.Add(3, new object());
        Grid.WorldIdx[13] = 3;
        var positions = new[] { new Vector3(12.5f, 4.5f, 0f), new Vector3(13.5f, 5.5f, 0f) };
        var data = new[] { new object(), new object() };
        var received = new List<object>();
        var notifications = new Notification[2];
        for (int i = 0; i < notifications.Length; i++)
        {
            var plant = CreatePlant(12 + i);
            plant.transform.position = positions[i];
            notifications[i] = PlantNotification();
            notifications[i].customClickData = data[i];
            notifications[i].customClickCallback = value => received.Add(value);
            plant.AddOrGet<Notifier>().Add(notifications[i]);
            plant.transform.position = new Vector3(99f, 99f, 0f);
        }

        Assert.Equal(notifications[0].titleText, notifications[1].titleText);
        for (int click = 0; click < 4; click++)
        {
            int index = click % notifications.Length;
            var notification = notifications[index];
            notification.customClickCallback(notification.customClickData);

            Assert.Equal(2 + index, camera.WorldId);
            Assert.Equal(positions[index], camera.Position);
            Assert.Same(data[index], notification.customClickData);
        }
        Assert.Equal(new[] { data[0], data[1], data[0], data[1] }, received);
        Assert.Empty(Debug.Warnings);
    }

    [Fact]
    public void InvalidPlantCellLeavesNotificationUnchangedAndReportsWarning()
    {
        var notification = PlantNotification();

        CreatePlant(-1).AddOrGet<Notifier>().Add(notification);

        Assert.Null(notification.customClickCallback);
        Assert.Single(Debug.Warnings);
    }

    [Fact]
    public void RemovedWorldDoesNotAttemptCameraNavigation()
    {
        var notification = PlantNotification();
        CreatePlant(12).AddOrGet<Notifier>().Add(notification);
        cluster.Worlds.Remove(2);

        notification.customClickCallback(notification.customClickData);

        Assert.Null(camera.WorldId);
        Assert.Single(Debug.Warnings);
    }

    [Fact]
    public void MissingCameraReportsWarningInsteadOfFailing()
    {
        var notification = PlantNotification();
        CreatePlant(12).AddOrGet<Notifier>().Add(notification);
        CameraController.Instance = null;

        notification.customClickCallback(notification.customClickData);

        Assert.Single(Debug.Warnings);
    }

    [Fact]
    public void OtherNotificationsAreUnchanged()
    {
        var notification = new Notification();
        new GameObject { Cell = 12 }.AddOrGet<Notifier>().Add(notification);

        Assert.Null(notification.customClickCallback);
    }

    [Fact]
    public void MatchingTitleOnUnrelatedNotifierIsUnchanged()
    {
        var notification = PlantNotification();
        new GameObject { Cell = 12 }.AddOrGet<Notifier>().Add(notification);

        Assert.Null(notification.customClickCallback);
    }

    [Fact]
    public void ReaddingNotificationDoesNotWrapCallbackAgain()
    {
        var notifier = CreatePlant(12).AddOrGet<Notifier>();
        var notification = PlantNotification();
        notifier.Add(notification);
        var callback = notification.customClickCallback;

        notifier.Add(notification);

        Assert.Same(callback, notification.customClickCallback);
    }

    [Fact]
    public void PlantedDecorativePlantDeathCreatesClickableWarning()
    {
        var (plant, reporter, notifier) = CreateMonitoredPlant();
        plant.transform.position = new Vector3(12.5f, 4.5f, 0f);

        reporter.Trigger((int)GameHashes.Died);

        var notification = Assert.Single(notifier.Notifications);
        notification.customClickCallback(notification.customClickData);
        Assert.Equal(2, camera.WorldId);
        Assert.Equal(new Vector3(12.5f, 4.5f, 0f), camera.Position);
    }

    [Fact]
    public void ExistingPlantDeathWarningIsNotDuplicated()
    {
        var (_, reporter, notifier) = CreateMonitoredPlant();
        notifier.Add(new Notification(STRINGS.CREATURES.STATUSITEMS.PLANTDEATH.NOTIFICATION));

        reporter.Trigger((int)GameHashes.Died);

        Assert.Single(notifier.Notifications);
    }

    [Fact]
    public void WheezewortWithoutPlantTagGetsADeathWarning()
    {
        var plant = new GameObject { Cell = 12 };
        var prefab = plant.AddOrGet<KPrefabID>();
        plant.AddOrGet<ColdBreather>();
        plant.AddOrGet<ReceptacleMonitor>().Replanted = true;
        var notifier = plant.AddOrGet<Notifier>();
        PlantReporterRegistration.Postfix(prefab);
        var reporter = plant.GetComponent<PlantDeathReporter>();
        Assert.NotNull(reporter);
        reporter.Initialize();

        reporter.Trigger((int)GameHashes.Died);

        var notification = Assert.Single(notifier.Notifications);
        notification.customClickCallback(notification.customClickData);
        Assert.Equal(2, camera.WorldId);
    }

    [Fact]
    public void DisabledNotifierDoesNotAttachCallback()
    {
        var notifier = CreatePlant(12).AddOrGet<Notifier>();
        notifier.DisableNotifications = true;
        var notification = PlantNotification();

        notifier.Add(notification);

        Assert.Null(notification.customClickCallback);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void WildOrUprootedPlantsDoNotCreateWarnings(bool replanted, bool uprooted)
    {
        var (plant, reporter, notifier) = CreateMonitoredPlant();
        plant.GetComponent<ReceptacleMonitor>().Replanted = replanted;
        if (uprooted)
            plant.GetComponent<KPrefabID>().Tags.Add(GameTags.Uprooted);

        reporter.Trigger((int)GameHashes.Died);

        Assert.Empty(notifier.Notifications);
    }

    private static (GameObject, PlantDeathReporter, Notifier) CreateMonitoredPlant()
    {
        var plant = new GameObject { Cell = 12 };
        var prefab = plant.AddOrGet<KPrefabID>();
        prefab.Tags.Add(GameTags.Plant);
        plant.AddOrGet<ReceptacleMonitor>().Replanted = true;
        var notifier = plant.AddOrGet<Notifier>();
        PlantReporterRegistration.Postfix(prefab);
        var reporter = plant.GetComponent<PlantDeathReporter>();
        Assert.NotNull(reporter);
        reporter.Initialize();
        return (plant, reporter, notifier);
    }

    private static GameObject CreatePlant(int cell)
    {
        var plant = new GameObject { Cell = cell };
        plant.AddOrGet<PlantDeathReporter>();
        return plant;
    }

    private static Notification PlantNotification() =>
        new Notification(STRINGS.CREATURES.STATUSITEMS.PLANTDEATH.NOTIFICATION);
}
