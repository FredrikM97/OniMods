using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal static class SuitNetworkUI
    {
        internal static void AddPanelFrame(GameObject panel)
        {
            var frame = new GameObject("SuitNetworksPanelFrame",
                typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            frame.transform.SetParent(panel.transform, false);
            frame.transform.SetAsFirstSibling();

            RectTransform rect = frame.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            frame.GetComponent<LayoutElement>().ignoreLayout = true;
            Image image = frame.GetComponent<Image>();
            image.color = new Color32(39, 44, 60, 245);
            image.raycastTarget = false;

            Outline outline = frame.GetComponent<Outline>();
            outline.effectColor = new Color32(82, 92, 116, 255);
            outline.effectDistance = new Vector2(1, -1);
            outline.useGraphicAlpha = false;
        }

        internal static void AddClippedPanelFrame(GameObject panel)
        {
            AddPanelFrame(panel);
            RectMask2D clip = panel.GetComponent<RectMask2D>();
            if (clip == null)
                clip = panel.AddComponent<RectMask2D>();
            clip.enabled = true;

            var scrollSurface = new GameObject("PanelScrollSurface",
                typeof(RectTransform), typeof(Image));
            scrollSurface.transform.SetParent(panel.transform, false);
            scrollSurface.transform.SetAsFirstSibling();
            RectTransform surfaceRect = scrollSurface.GetComponent<RectTransform>();
            surfaceRect.anchorMin = Vector2.zero;
            surfaceRect.anchorMax = Vector2.one;
            surfaceRect.offsetMin = Vector2.zero;
            surfaceRect.offsetMax = Vector2.zero;
            Image surface = scrollSurface.GetComponent<Image>();
            surface.color = Color.clear;
            surface.raycastTarget = true;

            if (panel.GetComponent<SuitNetworkPanelScrollForwarder>() == null)
                panel.AddComponent<SuitNetworkPanelScrollForwarder>();
        }

        internal static Image AddDoorStyleRowBackground(GameObject row, bool alternate)
        {
            var background = new GameObject("SuitNetworksRowBackground",
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            background.transform.SetParent(row.transform, false);
            background.transform.SetAsFirstSibling();

            RectTransform rect = background.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            background.GetComponent<LayoutElement>().ignoreLayout = true;
            Image image = background.GetComponent<Image>();
            image.color = alternate
                ? new Color32(160, 172, 187, 255)
                : new Color32(174, 184, 197, 255);
            image.raycastTarget = true;
            return image;
        }

        internal static void AddStencilViewportMask(GameObject scrollPane)
        {
            ScrollRect scrollRect = scrollPane.GetComponent<ScrollRect>();
            if (scrollRect == null || scrollRect.viewport == null)
                throw new System.InvalidOperationException("PLib scroll pane has no viewport to mask.");

            GameObject viewport = scrollRect.viewport.gameObject;
            RectMask2D rectMask = viewport.GetComponent<RectMask2D>();
            if (rectMask == null)
                rectMask = viewport.AddComponent<RectMask2D>();
            rectMask.enabled = true;

            RawImage maskGraphic = viewport.GetComponent<RawImage>();
            if (maskGraphic == null)
                maskGraphic = viewport.AddComponent<RawImage>();
            maskGraphic.texture = Texture2D.whiteTexture;
            maskGraphic.raycastTarget = false;

            Mask mask = viewport.GetComponent<Mask>();
            if (mask == null)
                mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;
        }

        internal static void SetFlexWidth(GameObject element, float flexWidth)
        {
            LayoutElement sizing = GetLayoutElement(element);
            sizing.minWidth = 0;
            sizing.preferredWidth = 0;
            sizing.flexibleWidth = flexWidth;
            sizing.layoutPriority = 2;
        }

        internal static void SetFixedHeight(GameObject element, float height)
        {
            LayoutElement sizing = GetLayoutElement(element);
            sizing.minHeight = height;
            sizing.preferredHeight = height;
            sizing.flexibleHeight = 0;
            sizing.layoutPriority = 2;
        }

        internal static void ClearRows(List<GameObject> rows)
        {
            foreach (GameObject row in rows)
                Object.Destroy(row);
            rows.Clear();
        }

        internal static void AddRow(GameObject parent, List<GameObject> rows, GameObject row)
        {
            row.transform.SetParent(parent.transform, false);
            rows.Add(row);
        }

        internal static void AddMessage(GameObject parent, List<GameObject> rows, string message)
        {
            var label = new PLabel("EmptyListMessage")
            {
                Text = message,
                TextStyle = PUITuning.Fonts.TextDarkStyle,
                FlexSize = new Vector2(1, 0)
            }.Build();
            AddRow(parent, rows, label);
        }

        internal static void SetNameFieldText(GameObject field, string value)
        {
            if (field == null)
                return;
            TMP_InputField input = field.GetComponent<TMP_InputField>();
            if (input != null)
                input.SetTextWithoutNotify(value ?? "");
        }

        internal static void SetButtonText(GameObject button, string value)
        {
            if (button == null)
                return;
            TMP_Text text = button.GetComponentInChildren<TMP_Text>();
            if (text != null)
                text.text = value;
        }

        private static LayoutElement GetLayoutElement(GameObject element)
        {
            BoxLayoutGroup boxLayout = element.GetComponent<BoxLayoutGroup>();
            LayoutElement sizing = null;
            foreach (LayoutElement candidate in element.GetComponents<LayoutElement>())
            {
                if (candidate == boxLayout)
                    continue;
                if (sizing == null || candidate.layoutPriority > sizing.layoutPriority)
                    sizing = candidate;
            }
            return sizing ?? element.AddComponent<LayoutElement>();
        }
    }

    internal sealed class SuitNetworkPanelScrollForwarder : MonoBehaviour, IScrollHandler
    {
        private ScrollRect scrollRect;

        internal void SetScrollTarget(ScrollRect target)
        {
            scrollRect = target;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (scrollRect == null || !scrollRect.isActiveAndEnabled)
                return;

            scrollRect.OnScroll(eventData);
        }
    }
}
