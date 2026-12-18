using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantPriorityGroups
{
    internal sealed class PriorityScreenExpansion
    {
        private const float MarginX = 80;
        private const float MarginY = 160;
        private readonly JobsTableScreen screen;
        private readonly List<SizedNode> chain = new List<SizedNode>();
        private RectTransform window;
        private Vector2 originalSize;
        private Vector2 originalPosition;
        private Vector3 originalScale;
        private ContentSizeFitter fitter;
        private LayoutElement windowLayout;
        private bool originalIgnoreLayout;
        private ContentSizeFitter.FitMode horizontalFit;
        private ContentSizeFitter.FitMode verticalFit;
        private RectTransform header;
        private LayoutElement headerLayout;
        private Vector2 originalHeaderSize;
        private float originalHeaderMinHeight, originalHeaderPreferredHeight, originalHeaderFlexibleHeight;
        private int originalHeaderLayoutPriority;
        private VerticalLayoutGroup windowVerticalLayout;
        private bool originalChildForceExpandHeight;

        // One object between the window and the scroll view, with the height settings it had.
        private sealed class SizedNode
        {
            internal RectTransform Rect;
            internal float Height;
            internal Vector2 SizeDelta;
            internal LayoutElement Layout;
            internal float MinHeight, PreferredHeight, FlexibleHeight;
            internal int LayoutPriority;
            internal ContentSizeFitter Fitter;
            internal ContentSizeFitter.FitMode VerticalFit;
        }

        internal bool Expanded { get; private set; }

        internal PriorityScreenExpansion(JobsTableScreen screen)
        {
            this.screen = screen;
        }

        internal void Toggle()
        {
            if (!Expanded)
                Expand();
            else
                Restore();
            LayoutRebuilder.ForceRebuildLayoutImmediate(window);
        }

        private void Expand()
        {
            window = (RectTransform)screen.transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(window);
            ScrollRect viewport = screen.scroll_content_transform.GetComponentInParent<ScrollRect>();
            if (viewport == null)
                throw new InvalidOperationException("The priorities screen has no scroll viewport.");
            originalSize = window.sizeDelta;
            originalPosition = window.anchoredPosition;
            originalScale = window.localScale;
            float originalWidth = window.rect.width;
            float originalHeight = window.rect.height;
            CaptureChain((RectTransform)viewport.transform);
            header = (RectTransform)screen.header_content_transform;
            originalHeaderSize = header.sizeDelta;
            float headerHeight = header.rect.height;
            headerLayout = header.gameObject.AddOrGet<LayoutElement>();
            originalHeaderMinHeight = headerLayout.minHeight;
            originalHeaderPreferredHeight = headerLayout.preferredHeight;
            originalHeaderFlexibleHeight = headerLayout.flexibleHeight;
            originalHeaderLayoutPriority = headerLayout.layoutPriority;
            headerLayout.layoutPriority = 10;
            headerLayout.minHeight = headerLayout.preferredHeight = headerHeight;
            headerLayout.flexibleHeight = 0;
            windowVerticalLayout = window.GetComponent<VerticalLayoutGroup>();
            if (windowVerticalLayout != null)
            {
                originalChildForceExpandHeight = windowVerticalLayout.childForceExpandHeight;
                // Extra height goes to the list only, not to the title bar or column header.
                windowVerticalLayout.childForceExpandHeight = false;
            }
            windowLayout = window.gameObject.AddOrGet<LayoutElement>();
            originalIgnoreLayout = windowLayout.ignoreLayout;
            windowLayout.ignoreLayout = true;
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
            float width = Mathf.Max(originalWidth, LayoutUtility.GetPreferredWidth(window));
            float scale = Mathf.Min(1, available.x / Mathf.Max(1, width));
            window.localScale = new Vector3(originalScale.x * scale, originalScale.y * scale, originalScale.z);
            // Scaling the window changes how much canvas space fits in its local units.
            available = Available(canvas);
            float height = available.y;
            window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            GrowChain(height - originalHeight);
            header.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, headerHeight);
            window.position = canvas.TransformPoint(canvas.rect.center) +
                window.TransformVector(new Vector3((window.pivot.x - 0.5f) * width,
                    (window.pivot.y - 0.5f) * height, 0));
            Expanded = true;
        }

        // The list's height can be set on the scroll view or on any container above it.
        // Every one of them must grow, or the list spills out of a container that kept its size.
        private void CaptureChain(RectTransform scroll)
        {
            chain.Clear();
            for (Transform node = scroll; node != null && node != window; node = node.parent)
            {
                var rect = (RectTransform)node;
                LayoutElement layout = rect.gameObject.AddOrGet<LayoutElement>();
                ContentSizeFitter nodeFitter = rect.GetComponent<ContentSizeFitter>();
                chain.Add(new SizedNode
                {
                    Rect = rect,
                    Height = rect.rect.height,
                    SizeDelta = rect.sizeDelta,
                    Layout = layout,
                    MinHeight = layout.minHeight,
                    PreferredHeight = layout.preferredHeight,
                    FlexibleHeight = layout.flexibleHeight,
                    LayoutPriority = layout.layoutPriority,
                    Fitter = nodeFitter,
                    VerticalFit = nodeFitter == null ? default : nodeFitter.verticalFit
                });
            }
            if (chain.Count == 0 || chain[chain.Count - 1].Rect.parent != window)
                throw new InvalidOperationException("The priorities scroll view is not inside its window.");
        }

        private void GrowChain(float extra)
        {
            // Outermost first, so stretched children are sized against their already grown parent.
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                SizedNode node = chain[i];
                float height = Mathf.Max(1, node.Height + extra);
                if (node.Fitter != null)
                    node.Fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
                // A fixed minimum keeps native layout groups from compressing the list again.
                node.Layout.layoutPriority = 10;
                node.Layout.minHeight = node.Layout.preferredHeight = height;
                node.Layout.flexibleHeight = 0;
                node.Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }
        }

        private void Restore()
        {
            foreach (SizedNode node in chain)
            {
                node.Layout.minHeight = node.MinHeight;
                node.Layout.preferredHeight = node.PreferredHeight;
                node.Layout.flexibleHeight = node.FlexibleHeight;
                node.Layout.layoutPriority = node.LayoutPriority;
                if (node.Fitter != null)
                    node.Fitter.verticalFit = node.VerticalFit;
                node.Rect.sizeDelta = node.SizeDelta;
            }
            chain.Clear();
            window.sizeDelta = originalSize;
            window.anchoredPosition = originalPosition;
            window.localScale = originalScale;
            headerLayout.minHeight = originalHeaderMinHeight;
            headerLayout.preferredHeight = originalHeaderPreferredHeight;
            headerLayout.flexibleHeight = originalHeaderFlexibleHeight;
            headerLayout.layoutPriority = originalHeaderLayoutPriority;
            header.sizeDelta = originalHeaderSize;
            if (windowVerticalLayout != null)
                windowVerticalLayout.childForceExpandHeight = originalChildForceExpandHeight;
            windowLayout.ignoreLayout = originalIgnoreLayout;
            if (fitter != null)
            {
                fitter.horizontalFit = horizontalFit;
                fitter.verticalFit = verticalFit;
            }
            Expanded = false;
        }

        // The canvas area left after screen margins, in the window's local units.
        private Vector3 Available(RectTransform canvas)
        {
            return window.InverseTransformVector(canvas.TransformVector(new Vector3(
                Mathf.Max(1, canvas.rect.width - MarginX), Mathf.Max(1, canvas.rect.height - MarginY), 0)));
        }
    }
}
