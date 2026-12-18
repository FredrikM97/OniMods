using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    public sealed class SuitNetworkClippingTests
    {
        [Fact]
        public void ViewportClipsBothTextAndAnimatedPortraitsWithoutShowingTheMask()
        {
            var scrollPane = new GameObject();
            ScrollRect scroll = scrollPane.AddComponent<ScrollRect>();
            var viewport = new GameObject { Parent = scrollPane };
            scroll.viewport = viewport.transform;

            SuitNetworkUI.EnsureViewportClip(scrollPane);

            Assert.True(viewport.GetComponent<RectMask2D>().enabled);
            Mask mask = viewport.GetComponent<Mask>();
            Assert.True(mask.enabled);
            Assert.False(mask.showMaskGraphic);
            Image image = viewport.GetComponent<Image>();
            Assert.True(image.enabled);
            Assert.Equal(Color.white, image.color);
            Assert.False(image.raycastTarget);
            Assert.Null(scrollPane.GetComponent<Mask>());
        }

        [Fact]
        public void ExistingViewportMasksAreReusedAndReenabled()
        {
            var scrollPane = new GameObject();
            ScrollRect scroll = scrollPane.AddComponent<ScrollRect>();
            var viewport = new GameObject { Parent = scrollPane };
            scroll.viewport = viewport.transform;
            RectMask2D rectMask = viewport.AddComponent<RectMask2D>();
            rectMask.enabled = false;
            Mask mask = viewport.AddComponent<Mask>();
            mask.enabled = false;
            Image image = viewport.AddComponent<Image>();
            image.enabled = false;
            image.color = new Color();

            SuitNetworkUI.EnsureViewportClip(scrollPane);
            SuitNetworkUI.EnsureViewportClip(scrollPane);

            Assert.Same(rectMask, viewport.GetComponent<RectMask2D>());
            Assert.Same(mask, viewport.GetComponent<Mask>());
            Assert.Same(image, viewport.GetComponent<Image>());
            Assert.True(rectMask.enabled);
            Assert.True(mask.enabled);
            Assert.False(mask.showMaskGraphic);
            Assert.True(image.enabled);
            Assert.Equal(Color.white, image.color);
        }
    }
}
