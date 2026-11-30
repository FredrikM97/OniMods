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
        var plant = new StandardCropPlant { Cell = 12 };
        plant.transform.position = position;
        var notification = new Notification();
        camera.OrthographicSize = 23f;

        PlantDeathNotificationPatch.Postfix(plant, notification);
        plant.transform = null;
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
        var notification = new Notification
        {
            customClickData = data,
            customClickCallback = received =>
            {
                Assert.Same(data, received);
                Assert.Null(camera.WorldId);
                calls++;
            }
        };

        PlantDeathNotificationPatch.Postfix(new StandardCropPlant { Cell = 12 }, notification);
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
        var plant = new StandardCropPlant { Cell = 12 };
        plant.transform.position = new Vector3(12.5f, 4.5f, 0f);
        var notification = new Notification();

        PlantDeathNotificationPatch.Postfix(plant, notification);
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
            var plant = new StandardCropPlant { Cell = 12 + i };
            plant.transform.position = positions[i];
            notifications[i] = new Notification
            {
                customClickData = data[i],
                customClickCallback = value => received.Add(value)
            };
            PlantDeathNotificationPatch.Postfix(plant, notifications[i]);
            plant.transform = null;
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
        var notification = new Notification();

        PlantDeathNotificationPatch.Postfix(new StandardCropPlant { Cell = -1 }, notification);

        Assert.Null(notification.customClickCallback);
        Assert.Single(Debug.Warnings);
    }

    [Fact]
    public void RemovedWorldDoesNotAttemptCameraNavigation()
    {
        var notification = new Notification();
        PlantDeathNotificationPatch.Postfix(new StandardCropPlant { Cell = 12 }, notification);
        cluster.Worlds.Remove(2);

        notification.customClickCallback(notification.customClickData);

        Assert.Null(camera.WorldId);
        Assert.Single(Debug.Warnings);
    }

    [Fact]
    public void MissingCameraReportsWarningInsteadOfFailing()
    {
        var notification = new Notification();
        PlantDeathNotificationPatch.Postfix(new StandardCropPlant { Cell = 12 }, notification);
        CameraController.Instance = null;

        notification.customClickCallback(notification.customClickData);

        Assert.Single(Debug.Warnings);
    }
}
