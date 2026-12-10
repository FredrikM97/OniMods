using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    public sealed class SuitNetworkPortraitTests
    {
        [Fact]
        public void StandardInactivePrefabCreatesAnActiveNonBlockingPortraitForTheDuplicant()
        {
            var prefabObject = new GameObject { activeSelf = false };
            CrewPortrait prefab = prefabObject.AddComponent<CrewPortrait>();
            Assets.UIPrefabs.TableScreenWidgets.MinionPortrait = prefabObject;
            var parent = new GameObject();
            var identity = new MinionAssignablesProxy();

            CrewPortrait selected = SuitNetworkPortrait.GetPrefab();
            CrewPortrait portrait = SuitNetworkPortrait.Create(selected, parent, identity);

            Assert.Same(prefab, selected);
            Assert.NotSame(prefab, portrait);
            Assert.True(portrait.gameObject.activeSelf);
            Assert.Same(parent, portrait.gameObject.Parent);
            Assert.Same(identity, portrait.Identity);
            Assert.False(portrait.JobEnabled);
            Assert.False(portrait.useLabels);
            Assert.False(portrait.duplicantName.gameObject.activeSelf);
            Assert.False(portrait.duplicantJob.gameObject.activeSelf);
            Assert.False(portrait.subTitle.gameObject.activeSelf);
            Assert.True(prefab.useLabels);
            Assert.True(prefab.duplicantName.gameObject.activeSelf);
            Assert.Equal(1f, portrait.Alpha);
            Assert.All(portrait.Graphics, graphic => Assert.False(graphic.raycastTarget));
        }

        [Fact]
        public void MissingPortraitPrefabIsReported()
        {
            Assets.UIPrefabs.TableScreenWidgets.MinionPortrait = new GameObject();
            Debug.Errors.Clear();

            Assert.Null(SuitNetworkPortrait.GetPrefab());
            Assert.Single(Debug.Errors);
        }
    }
}

namespace UnityEngine
{
    public static class Debug
    {
        public static readonly List<string> Errors = new();
        public static void LogError(object message) => Errors.Add(message.ToString());
    }
}

namespace UnityEngine.UI
{
    public sealed class Graphic
    {
        public bool raycastTarget = true;
    }
}

public static class Assets
{
    public static UIPrefabData UIPrefabs = new();

    public sealed class UIPrefabData
    {
        public TableScreenAssets TableScreenWidgets = new();
    }

    public sealed class TableScreenAssets
    {
        public GameObject MinionPortrait;
    }
}

public sealed class MinionAssignablesProxy { }

public sealed class LocText : KMonoBehaviour { }

public sealed class CrewPortrait : KMonoBehaviour
{
    public bool useLabels = true;
    public LocText duplicantName = new();
    public LocText duplicantJob = new();
    public LocText subTitle = new();
    public MinionAssignablesProxy Identity;
    public bool JobEnabled;
    public float Alpha;
    public Graphic[] Graphics = { new Graphic(), new Graphic() };

    public void SetIdentityObject(MinionAssignablesProxy identity, bool jobEnabled)
    {
        Identity = identity;
        JobEnabled = jobEnabled;
    }

    public void SetAlpha(float alpha) => Alpha = alpha;
    public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class =>
        Graphics.OfType<T>().ToArray();
}

public static class Util
{
    public static T KInstantiateUI<T>(GameObject original, GameObject parent, bool forceActive)
        where T : KMonoBehaviour, new()
    {
        var clone = new GameObject
        {
            activeSelf = forceActive || original.activeSelf,
            Parent = parent
        };
        return clone.AddComponent<T>();
    }
}
