using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal static partial class SuitNetworkUI
    {
        internal static void EnsureViewportClip(GameObject scrollPane)
        {
            ScrollRect scrollRect = scrollPane.GetComponent<ScrollRect>();
            if (scrollRect == null || scrollRect.viewport == null)
                throw new System.InvalidOperationException("PLib scroll pane has no viewport to mask.");

            GameObject viewport = scrollRect.viewport.gameObject;
            RectMask2D rectMask = viewport.GetComponent<RectMask2D>();
            if (rectMask == null)
                rectMask = viewport.AddComponent<RectMask2D>();
            rectMask.enabled = true;

            // ONI's animated portraits support stencil masks, not RectMask2D clipping.
            Image maskImage = viewport.GetComponent<Image>();
            if (maskImage == null)
                maskImage = viewport.AddComponent<Image>();
            maskImage.color = Color.white;
            maskImage.raycastTarget = false;
            maskImage.enabled = true;

            Mask mask = viewport.GetComponent<Mask>();
            if (mask == null)
                mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            mask.enabled = true;
        }
    }
}
