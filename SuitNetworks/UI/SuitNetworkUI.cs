using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal static partial class SuitNetworkUI
    {
        private const float TextInset = 7;

        internal static void AddPanelFrame(GameObject panel)
        {
            Image image = AddBackground(panel, "SuitNetworksPanelFrame",
                new Color32(39, 44, 60, 245), false);
            Outline outline = image.gameObject.AddComponent<Outline>();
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
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            scrollSurface.transform.SetParent(panel.transform, false);
            scrollSurface.transform.SetAsFirstSibling();
            RectTransform surfaceRect = scrollSurface.GetComponent<RectTransform>();
            surfaceRect.anchorMin = Vector2.zero;
            surfaceRect.anchorMax = Vector2.one;
            surfaceRect.offsetMin = Vector2.zero;
            surfaceRect.offsetMax = Vector2.zero;
            // Without this PLib lays the surface out as a zero-height row, so it catches no scrolling.
            scrollSurface.GetComponent<LayoutElement>().ignoreLayout = true;
            Image surface = scrollSurface.GetComponent<Image>();
            surface.color = Color.clear;
            surface.raycastTarget = true;

            if (panel.GetComponent<SuitNetworkPanelScrollForwarder>() == null)
                panel.AddComponent<SuitNetworkPanelScrollForwarder>();
        }

        internal static Image AddDoorStyleRowBackground(GameObject row, bool alternate)
        {
            return AddBackground(row, "SuitNetworksRowBackground", alternate
                ? new Color32(160, 172, 187, 255)
                : new Color32(174, 184, 197, 255), true);
        }

        private static Image AddBackground(GameObject parent, string name, Color color, bool raycastTarget)
        {
            var background = new GameObject(name,
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            background.transform.SetParent(parent.transform, false);
            background.transform.SetAsFirstSibling();

            RectTransform rect = background.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            background.GetComponent<LayoutElement>().ignoreLayout = true;
            Image image = background.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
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
            {
                row.SetActive(false);
                Object.Destroy(row);
            }
            rows.Clear();
        }

        internal static void AddRow(GameObject parent, List<GameObject> rows, GameObject row)
        {
            row.transform.SetParent(parent.transform, false);
            rows.Add(row);
        }

        internal static void AddMessage(GameObject parent, List<GameObject> rows, string message)
        {
            AddRow(parent, rows, CreateMessage("EmptyListMessage", message));
        }

        // Messages sit on the dark panel, so they use light text that shortens instead of overflowing.
        internal static GameObject CreateMessage(string name, string message)
        {
            return new PLabel(name)
            {
                Text = message,
                TextStyle = PUITuning.Fonts.UILightStyle,
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go => FitTextToWidth(go, TextAlignmentOptions.Center)).Build();
        }

        // PLib keeps label text at its full width, so long text pushes rows wider than their list.
        // Stretching the text over the locked label lets the text shorten with an ellipsis instead.
        internal static void FitTextToWidth(GameObject label, TextAlignmentOptions alignment)
        {
            TMP_Text text = label.GetComponentInChildren<TMP_Text>();
            if (text == null)
                return;
            RectTransform rect = Util.rectTransform(text.gameObject);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            text.margin = new Vector4(TextInset, 0, TextInset, 0);
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            SetFlexWidth(label, 1);
        }

        // PTextField has no KImage: colour its text area and its 1px border image directly.
        internal static void SetTextFieldColors(GameObject field, Color background, Color border)
        {
            TMP_InputField input = field.GetComponent<TMP_InputField>();
            Image area = input == null || input.textViewport == null
                ? null
                : input.textViewport.GetComponent<Image>();
            if (area != null)
                area.color = background;
            Image frame = field.GetComponent<Image>();
            if (frame != null)
                frame.color = border;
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
