using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal sealed class SuitNetworkPortraitViewport : MonoBehaviour
    {
        private readonly List<CrewPortrait> portraits = new List<CrewPortrait>();
        private readonly Vector3[] viewportCorners = new Vector3[4];
        private readonly Vector3[] maskCorners = new Vector3[4];
        private readonly Vector3[] portraitCorners = new Vector3[4];

        private ScrollRect scrollRect;
        private bool dirty = true;

        internal void Initialize(ScrollRect scrollRect)
        {
            if (this.scrollRect != null)
                this.scrollRect.onValueChanged.RemoveListener(OnScrollChanged);

            this.scrollRect = scrollRect;
            if (this.scrollRect == null)
                throw new System.ArgumentNullException(nameof(scrollRect));
            this.scrollRect.onValueChanged.AddListener(OnScrollChanged);
            dirty = true;
        }

        internal void SetPortraits(IList<CrewPortrait> visiblePortraits)
        {
            portraits.Clear();
            if (visiblePortraits != null)
                portraits.AddRange(visiblePortraits);
            dirty = true;
        }

        internal void MarkDirty()
        {
            dirty = true;
        }

        private void LateUpdate()
        {
            if (!dirty)
                return;
            dirty = false;
            if (scrollRect == null || scrollRect.viewport == null)
                return;

            scrollRect.viewport.GetWorldCorners(viewportCorners);
            Rect viewportBounds = GetBounds(viewportCorners);
            for (Transform current = scrollRect.viewport; current != null; current = current.parent)
            {
                RectMask2D mask = current.GetComponent<RectMask2D>();
                RectTransform maskRect = current as RectTransform;
                if (mask == null || !mask.isActiveAndEnabled || maskRect == null)
                    continue;

                maskRect.GetWorldCorners(maskCorners);
                viewportBounds = Intersect(viewportBounds, GetBounds(maskCorners));
            }

            foreach (CrewPortrait portrait in portraits)
            {
                if (portrait == null || portrait.controller == null)
                    continue;

                RectTransform portraitRect = portrait.GetComponent<RectTransform>();
                if (portraitRect == null)
                    continue;
                portraitRect.GetWorldCorners(portraitCorners);
                bool fullyVisible = Contains(viewportBounds, GetBounds(portraitCorners));
                GameObject animation = portrait.controller.gameObject;
                if (animation.activeSelf != fullyVisible)
                    animation.SetActive(fullyVisible);
            }
        }

        private void OnScrollChanged(Vector2 position)
        {
            dirty = true;
        }

        private void OnRectTransformDimensionsChange()
        {
            dirty = true;
        }

        private void OnDestroy()
        {
            if (scrollRect != null)
                scrollRect.onValueChanged.RemoveListener(OnScrollChanged);
        }

        private static Rect GetBounds(Vector3[] corners)
        {
            float minX = Mathf.Min(Mathf.Min(corners[0].x, corners[1].x),
                Mathf.Min(corners[2].x, corners[3].x));
            float maxX = Mathf.Max(Mathf.Max(corners[0].x, corners[1].x),
                Mathf.Max(corners[2].x, corners[3].x));
            float minY = Mathf.Min(Mathf.Min(corners[0].y, corners[1].y),
                Mathf.Min(corners[2].y, corners[3].y));
            float maxY = Mathf.Max(Mathf.Max(corners[0].y, corners[1].y),
                Mathf.Max(corners[2].y, corners[3].y));
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static Rect Intersect(Rect first, Rect second)
        {
            return Rect.MinMaxRect(
                Mathf.Max(first.xMin, second.xMin),
                Mathf.Max(first.yMin, second.yMin),
                Mathf.Min(first.xMax, second.xMax),
                Mathf.Min(first.yMax, second.yMax));
        }

        private static bool Contains(Rect viewport, Rect portrait)
        {
            return portrait.xMin >= viewport.xMin && portrait.xMax <= viewport.xMax &&
                portrait.yMin >= viewport.yMin && portrait.yMax <= viewport.yMax;
        }
    }
}
