using System;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantPriorityGroups
{
    internal sealed class PriorityScreenExpansion
    {
        private const float MarginX = 80;
        private const float MarginY = 160;
        private readonly JobsTableScreen screen;
        private RectTransform window;
        private RectTransform scroll;
        private Vector2 originalSize;
        private Vector2 originalScrollSize;
        private Vector2 originalPosition;
        private Vector3 originalScale;
        private float originalWidth;
        private float chromeHeight;
        private LayoutElement scrollLayout;
        private float originalMinHeight;
        private float originalPreferredHeight;
        private float originalFlexibleHeight;
        private ContentSizeFitter fitter;
        private ContentSizeFitter.FitMode horizontalFit;
        private ContentSizeFitter.FitMode verticalFit;

        internal bool Expanded { get; private set; }

        internal PriorityScreenExpansion(JobsTableScreen screen)
        {
            this.screen = screen;
        }

        internal void Toggle()
        {
            if (!Expanded)
            {
                window = (RectTransform)screen.transform;
                ScrollRect viewport = screen.scroll_content_transform.GetComponentInParent<ScrollRect>();
                if (viewport == null)
                    throw new InvalidOperationException("The priorities screen has no scroll viewport.");
                scroll = (RectTransform)viewport.transform;
                originalSize = window.sizeDelta;
                originalPosition = window.anchoredPosition;
                originalScale = window.localScale;
                originalWidth = window.rect.width;
                chromeHeight = Mathf.Max(0, window.rect.height - scroll.rect.height);
                originalScrollSize = scroll.sizeDelta;
                scrollLayout = scroll.gameObject.AddOrGet<LayoutElement>();
                originalMinHeight = scrollLayout.minHeight;
                originalPreferredHeight = scrollLayout.preferredHeight;
                originalFlexibleHeight = scrollLayout.flexibleHeight;
                fitter = window.GetComponent<ContentSizeFitter>();
                if (fitter != null)
                {
                    horizontalFit = fitter.horizontalFit;
                    verticalFit = fitter.verticalFit;
                    fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
                }
                RectTransform canvas = (RectTransform)screen.GetComponentInParent<Canvas>().rootCanvas.transform;
                Vector3 available = Available(canvas);
                // Keep the table's natural width instead of squeezing fixed-width columns.
                float width = Mathf.Max(originalWidth, LayoutUtility.GetMinWidth(window));
                float scale = Mathf.Min(1, available.x / Mathf.Max(1, width));
                window.localScale = new Vector3(originalScale.x * scale, originalScale.y * scale,
                    originalScale.z);
                // Scaling the window changes how much canvas space fits in its local units.
                available = Available(canvas);
                float height = available.y;
                scrollLayout.minHeight = 0;
                scrollLayout.preferredHeight = Mathf.Max(1, height - chromeHeight);
                scrollLayout.flexibleHeight = 1;
                window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                scroll.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, scrollLayout.preferredHeight);
                window.position = canvas.TransformPoint(canvas.rect.center) +
                    window.TransformVector(new Vector3((window.pivot.x - 0.5f) * width,
                        (window.pivot.y - 0.5f) * height, 0));
                Expanded = true;
            }
            else
            {
                scrollLayout.minHeight = originalMinHeight;
                scrollLayout.preferredHeight = originalPreferredHeight;
                scrollLayout.flexibleHeight = originalFlexibleHeight;
                scroll.sizeDelta = originalScrollSize;
                window.sizeDelta = originalSize;
                window.anchoredPosition = originalPosition;
                window.localScale = originalScale;
                if (fitter != null)
                {
                    fitter.horizontalFit = horizontalFit;
                    fitter.verticalFit = verticalFit;
                }
                Expanded = false;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(window);
        }

        // The canvas area left after screen margins, in the window's local units.
        private Vector3 Available(RectTransform canvas)
        {
            return window.InverseTransformVector(canvas.TransformVector(new Vector3(
                Mathf.Max(1, canvas.rect.width - MarginX), Mathf.Max(1, canvas.rect.height - MarginY), 0)));
        }
    }
}
