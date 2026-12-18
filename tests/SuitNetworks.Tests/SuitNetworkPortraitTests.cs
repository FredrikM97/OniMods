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
            var identity = new GameObject().AddComponent<MinionAssignablesProxy>();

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
