using System;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantPriorityGroups
{
    internal sealed class PriorityScreenExpansion
    {
        private readonly JobsTableScreen screen;
        private RectTransform window;
        private RectTransform scroll;
        private Vector2 originalSize;
        private Vector2 originalScrollSize;
        private Vector2 originalPosition;
        private LayoutElement scrollLayout;
        private float originalMinHeight;
        private float originalPreferredHeight;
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
                originalScrollSize = scroll.sizeDelta;
                scrollLayout = scroll.gameObject.AddOrGet<LayoutElement>();
                originalMinHeight = scrollLayout.minHeight;
                originalPreferredHeight = scrollLayout.preferredHeight;
                fitter = window.GetComponent<ContentSizeFitter>();
                if (fitter != null)
                {
                    horizontalFit = fitter.horizontalFit;
                    verticalFit = fitter.verticalFit;
                    fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
                }
                RectTransform canvas = (RectTransform)screen.GetComponentInParent<Canvas>().rootCanvas.transform;
                Vector3 available = window.InverseTransformVector(canvas.TransformVector(
                    new Vector3(Mathf.Max(1, canvas.rect.width - 80),
                        Mathf.Max(1, canvas.rect.height - 160), 0)));
                float width = available.x;
                float height = available.y;
                float extraHeight = height - window.rect.height;
                scrollLayout.minHeight = scrollLayout.preferredHeight =
                    Mathf.Max(1, scroll.rect.height + extraHeight);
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
                scroll.sizeDelta = originalScrollSize;
                window.sizeDelta = originalSize;
                window.anchoredPosition = originalPosition;
                if (fitter != null)
                {
                    fitter.horizontalFit = horizontalFit;
                    fitter.verticalFit = verticalFit;
                }
                Expanded = false;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(window);
        }
    }
}
