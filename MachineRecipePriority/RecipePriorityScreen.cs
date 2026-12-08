using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MachineRecipePriority
{
    internal sealed class RecipePriorityScreen : MonoBehaviour
    {
        private ComplexFabricator target;
        private List<GameObject> toggles;
        private Dictionary<GameObject, List<ComplexRecipe>> recipes;
        private readonly List<int> slots = new List<int>();
        private readonly Dictionary<GameObject, int> originalOrder = new Dictionary<GameObject, int>();
        private RecipePriorityRow dragging;
        private RectTransform dragList;
        private bool dragGrid;
        private int startIndex;

        internal void Initialize(ComplexFabricator fabricator, List<GameObject> entries,
            Dictionary<GameObject, List<ComplexRecipe>> categories)
        {
            dragging = null;
            dragList = null;
            target = fabricator;
            toggles = entries;
            recipes = categories;
            slots.Clear();
            originalOrder.Clear();
            foreach (GameObject entry in entries)
            {
                originalOrder.Add(entry, originalOrder.Count);
                slots.Add(entry.transform.GetSiblingIndex());
                entry.AddOrGet<RecipePriorityRow>().Initialize(this, entries.Count > 1);
            }
            slots.Sort();
            RefreshOrder();
        }

        internal void RefreshOrder()
        {
            if (target == null || dragging != null)
                return;
            RecipePriority priority = target.GetComponent<RecipePriority>();
            toggles.Sort((a, b) =>
            {
                int comparison = CategoryRank(priority, a).CompareTo(CategoryRank(priority, b));
                return comparison != 0 ? comparison : originalOrder[a].CompareTo(originalOrder[b]);
            });
            ApplyLayout();
        }

        private int CategoryRank(RecipePriority priority, GameObject entry)
        {
            int rank = int.MaxValue;
            foreach (ComplexRecipe recipe in recipes[entry])
                rank = System.Math.Min(rank, priority.Rank(recipe.id));
            return rank;
        }

        internal bool BeginDrag(RecipePriorityRow row)
        {
            if (target == null || dragging != null || toggles.Count < 2)
                return false;
            dragging = row;
            dragList = (RectTransform)row.transform.parent;
            dragGrid = dragList.GetComponent<GridLayoutGroup>() != null;
            startIndex = toggles.IndexOf(row.gameObject);
            return true;
        }

        internal void Reposition(RecipePriorityRow row, Vector2 pointer, Camera camera)
        {
            if (dragging != row)
                return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(dragList, pointer, camera, out Vector2 position))
                return;
            int index = 0;
            foreach (GameObject entry in toggles)
            {
                if (entry == row.gameObject)
                    continue;
                RectTransform rect = (RectTransform)entry.transform;
                Vector3 center = dragList.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                bool sameLine = dragGrid && Mathf.Abs(position.y - center.y) < rect.rect.height * 0.5f;
                if (sameLine ? position.x > center.x : position.y < center.y)
                    index++;
            }
            int previous = toggles.IndexOf(row.gameObject);
            if (index == previous)
                return;
            toggles.RemoveAt(previous);
            toggles.Insert(index, row.gameObject);
            ApplyLayout();
        }

        internal void EndDrag(RecipePriorityRow row, bool commit)
        {
            if (dragging != row)
                return;
            dragging = null;
            dragList = null;
            int index = toggles.IndexOf(row.gameObject);
            if (index == startIndex)
                return;
            if (!commit || target == null)
            {
                toggles.RemoveAt(index);
                toggles.Insert(startIndex, row.gameObject);
                ApplyLayout();
                return;
            }
            var ids = new List<string>();
            RecipePriority priority = target.GetComponent<RecipePriority>();
            foreach (GameObject entry in toggles)
            {
                List<ComplexRecipe> category = new List<ComplexRecipe>(recipes[entry]);
                var original = new Dictionary<string, int>();
                for (int i = 0; i < category.Count; i++)
                    original.Add(category[i].id, i);
                // Keep ingredient variants in their existing priority order within each entry.
                category.Sort((a, b) =>
                {
                    int comparison = priority.Rank(a.id).CompareTo(priority.Rank(b.id));
                    return comparison != 0 ? comparison : original[a.id].CompareTo(original[b.id]);
                });
                foreach (ComplexRecipe recipe in category)
                    ids.Add(recipe.id);
            }
            priority.SetDisplayedOrder(target, ids);
        }

        private void ApplyLayout()
        {
            for (int i = 0; i < toggles.Count; i++)
                toggles[i].transform.SetSiblingIndex(slots[i]);
            if (toggles.Count > 0)
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)toggles[0].transform.parent);
        }
    }

    internal sealed class RecipePriorityRow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        private const float ScrollEdge = 30f;
        private const float ScrollSpeed = 180f;
        private static readonly Color HoverColor = new Color(0.15f, 0.55f, 0.95f, 0.1f);
        private static readonly Color DragColor = new Color(0.15f, 0.55f, 0.95f, 0.3f);
        private static readonly Color IdleGripColor = new Color(0.05f, 0.1f, 0.16f, 0.7f);
        private static readonly Color HoverGripColor = new Color(0.1f, 0.2f, 0.3f, 0.85f);
        private static readonly Color DragGripColor = new Color(0.1f, 0.45f, 0.75f, 0.95f);
        private RecipePriorityScreen screen;
        private ScrollRect scroll;
        private RectTransform viewport;
        private Image highlight;
        private Image grip;
        private RectTransform preview;
        private RectTransform previewCanvas;
        private Vector2 previewOffset;
        private Vector2 pointer;
        private Camera eventCamera;
        private bool canDrag;
        private bool hovered;
        private bool active;
        private bool visualDirty;

        internal void Initialize(RecipePriorityScreen owner, bool draggable)
        {
            RemoveDragPreview();
            active = false;
            hovered = false;
            canDrag = draggable;
            screen = owner;
            scroll = GetComponentInParent<ScrollRect>();
            viewport = scroll == null ? null : scroll.viewport ?? (RectTransform)scroll.transform;
            if (highlight == null)
                CreateDragIndicator();
            highlight.color = Color.clear;
            grip.color = IdleGripColor;
            grip.gameObject.SetActive(canDrag);
            visualDirty = false;
        }

        private void CreateDragIndicator()
        {
            var overlay = new GameObject("RecipePriorityDragIndicator", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            RectTransform rect = (RectTransform)overlay.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            overlay.GetComponent<LayoutElement>().ignoreLayout = true;
            highlight = overlay.GetComponent<Image>();
            highlight.raycastTarget = false;
            highlight.color = Color.clear;

            var handle = new GameObject("DragGrip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform handleRect = (RectTransform)handle.transform;
            handleRect.SetParent(rect, false);
            handleRect.anchorMin = Vector2.one;
            handleRect.anchorMax = Vector2.one;
            handleRect.pivot = Vector2.one;
            handleRect.anchoredPosition = new Vector2(-2f, -2f);
            handleRect.sizeDelta = new Vector2(16f, 14f);
            grip = handle.GetComponent<Image>();
            grip.raycastTarget = false;
            grip.color = IdleGripColor;
            for (int i = 0; i < 3; i++)
            {
                var line = new GameObject("GripLine", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                RectTransform lineRect = (RectTransform)line.transform;
                lineRect.SetParent(handleRect, false);
                lineRect.anchorMin = Vector2.one;
                lineRect.anchorMax = Vector2.one;
                lineRect.pivot = Vector2.one;
                lineRect.anchoredPosition = new Vector2(-3f, -3f - i * 3f);
                lineRect.sizeDelta = new Vector2(10f, 1f);
                Image image = line.GetComponent<Image>();
                image.raycastTarget = false;
                image.color = new Color(1f, 1f, 1f, 0.9f);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            visualDirty = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            visualDirty = true;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                if (scroll != null)
                    scroll.OnBeginDrag(eventData);
                return;
            }
            if (!screen.BeginDrag(this))
                return;
            active = true;
            visualDirty = true;
            eventData.eligibleForClick = false;
            if (scroll != null)
                scroll.StopMovement();
            CreateDragPreview(eventData);
            UpdatePointer(eventData);
        }

        private void CreateDragPreview(PointerEventData eventData)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null || !(canvas.rootCanvas.transform is RectTransform canvasRect) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, eventData.position,
                    eventData.pressEventCamera, out Vector2 localPointer))
            {
                Debug.LogWarning("[MachineRecipePriority] Could not create the drag preview.");
                return;
            }

            RectTransform source = (RectTransform)transform;
            var container = new GameObject("RecipePriorityDragPreview", typeof(RectTransform), typeof(CanvasGroup));
            container.SetActive(false);
            preview = (RectTransform)container.transform;
            previewCanvas = canvasRect;
            preview.SetParent(canvasRect, false);
            preview.SetAsLastSibling();
            preview.anchorMin = new Vector2(0.5f, 0.5f);
            preview.anchorMax = preview.anchorMin;
            preview.pivot = source.pivot;
            preview.sizeDelta = source.rect.size;
            preview.localPosition = canvasRect.InverseTransformPoint(source.position);
            Vector3 sourceScale = source.lossyScale;
            Vector3 canvasScale = canvasRect.lossyScale;
            preview.localScale = new Vector3(sourceScale.x / canvasScale.x, sourceScale.y / canvasScale.y, 1f) * 1.04f;
            previewOffset = (Vector2)preview.localPosition - localPointer;
            CanvasGroup group = container.GetComponent<CanvasGroup>();
            group.alpha = 0.9f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var shadow = new GameObject("Shadow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform shadowRect = (RectTransform)shadow.transform;
            shadowRect.SetParent(preview, false);
            shadowRect.anchorMin = Vector2.zero;
            shadowRect.anchorMax = Vector2.one;
            shadowRect.offsetMin = new Vector2(4f, -4f);
            shadowRect.offsetMax = new Vector2(4f, -4f);
            Image shadowImage = shadow.GetComponent<Image>();
            shadowImage.color = new Color(0f, 0f, 0f, 0.35f);
            shadowImage.raycastTarget = false;

            GameObject copy = Instantiate(gameObject, preview, false);
            foreach (Behaviour component in copy.GetComponentsInChildren<Behaviour>(true))
            {
                if (component is Graphic graphic)
                    graphic.raycastTarget = false;
                else if (!(component is BaseMeshEffect) && !(component is Mask) && !(component is RectMask2D))
                    component.enabled = false;
            }
            RectTransform copyRect = (RectTransform)copy.transform;
            copyRect.anchorMin = Vector2.zero;
            copyRect.anchorMax = Vector2.one;
            copyRect.offsetMin = Vector2.zero;
            copyRect.offsetMax = Vector2.zero;
            copyRect.localScale = Vector3.one;
            container.SetActive(true);
        }

        private void RemoveDragPreview()
        {
            if (preview == null)
                return;
            preview.gameObject.SetActive(false);
            Destroy(preview.gameObject);
            preview = null;
            previewCanvas = null;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (active)
                UpdatePointer(eventData);
            else if (eventData.button != PointerEventData.InputButton.Left && scroll != null)
                scroll.OnDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!active)
            {
                if (eventData.button != PointerEventData.InputButton.Left && scroll != null)
                    scroll.OnEndDrag(eventData);
                return;
            }
            active = false;
            visualDirty = true;
            RemoveDragPreview();
            screen.EndDrag(this, true);
        }

        private void OnDisable()
        {
            if (active)
            {
                active = false;
                RemoveDragPreview();
                screen.EndDrag(this, false);
            }
            hovered = false;
            if (highlight != null)
            {
                highlight.color = Color.clear;
                grip.color = IdleGripColor;
            }
            visualDirty = false;
        }

        private void UpdatePointer(PointerEventData eventData)
        {
            pointer = eventData.position;
            eventCamera = eventData.pressEventCamera;
            screen.Reposition(this, pointer, eventCamera);
        }

        private void Update()
        {
            if (!active && !visualDirty)
                return;
            if (visualDirty)
            {
                Color color = active ? DragColor : canDrag && hovered ? HoverColor : Color.clear;
                Color gripColor = active ? DragGripColor : hovered ? HoverGripColor : IdleGripColor;
                float blend = Mathf.Clamp01(Time.unscaledDeltaTime * 12f);
                highlight.color = Color.Lerp(highlight.color, color, blend);
                grip.color = Color.Lerp(grip.color, gripColor, blend);
                if (highlight.color == color && grip.color == gripColor)
                {
                    highlight.color = color;
                    grip.color = gripColor;
                    visualDirty = false;
                }
            }
            if (active && preview != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(previewCanvas, pointer, eventCamera, out Vector2 previewPointer))
            {
                Vector2 destination = previewPointer + previewOffset;
                preview.localPosition = Vector2.Lerp(preview.localPosition, destination,
                    Mathf.Clamp01(Time.unscaledDeltaTime * 24f));
            }
            if (!active || viewport == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, pointer, eventCamera, out Vector2 position))
                return;
            Rect bounds = viewport.rect;
            float direction = position.y > bounds.yMax - ScrollEdge ? 1f :
                position.y < bounds.yMin + ScrollEdge ? -1f : 0f;
            float range = scroll.content.rect.height - bounds.height;
            if (direction == 0f || range <= 0f)
                return;
            float previous = scroll.verticalNormalizedPosition;
            scroll.verticalNormalizedPosition = Mathf.Clamp01(previous + direction * ScrollSpeed * Time.unscaledDeltaTime / range);
            if (previous != scroll.verticalNormalizedPosition)
                screen.Reposition(this, pointer, eventCamera);
        }
    }
}
