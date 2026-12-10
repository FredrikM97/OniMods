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
            // Refresh callbacks can run while the game is enumerating its toggle list.
            toggles = new List<GameObject>(entries);
            recipes = categories;
            slots.Clear();
            originalOrder.Clear();
            foreach (GameObject entry in entries)
            {
                originalOrder.Add(entry, originalOrder.Count);
                slots.Add(entry.transform.GetSiblingIndex());
                entry.AddOrGet<RecipePriorityRow>().Initialize(this);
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

    internal sealed class RecipePriorityRow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float ScrollEdge = 30f;
        private const float ScrollSpeed = 180f;
        private RecipePriorityScreen screen;
        private ScrollRect scroll;
        private RectTransform viewport;
        private RectTransform preview;
        private RectTransform previewCanvas;
        private CanvasGroup rowVisibility;
        private float originalAlpha;
        private Vector2 pointer;
        private Camera eventCamera;
        private bool active;
        private bool originalHidden;

        internal void Initialize(RecipePriorityScreen owner)
        {
            RemoveDragPreview();
            active = false;
            screen = owner;
            scroll = GetComponentInParent<ScrollRect>();
            viewport = scroll == null ? null : scroll.viewport ?? (RectTransform)scroll.transform;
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
            eventData.eligibleForClick = false;
            if (scroll != null)
                scroll.StopMovement();
            CreateDragPreview(eventData);
            if (preview != null)
            {
                if (rowVisibility == null || !rowVisibility.enabled)
                {
                    rowVisibility = GetComponent<CanvasGroup>();
                    if (rowVisibility == null || !rowVisibility.enabled)
                        rowVisibility = gameObject.AddComponent<CanvasGroup>();
                }
                originalAlpha = rowVisibility.alpha;
                rowVisibility.alpha = 0f;
                originalHidden = true;
            }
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
            preview.pivot = new Vector2(0.5f, 0.5f);
            preview.sizeDelta = source.rect.size;
            preview.localPosition = localPointer;
            Vector3 sourceScale = source.lossyScale;
            Vector3 canvasScale = canvasRect.lossyScale;
            preview.localScale = new Vector3(sourceScale.x / canvasScale.x, sourceScale.y / canvasScale.y, 1f) * 1.04f;
            CanvasGroup group = container.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = false;
            group.blocksRaycasts = false;

            GameObject copy = Instantiate(gameObject, preview, false);
            Graphic[] sourceGraphics = GetComponentsInChildren<Graphic>(true);
            Graphic[] copyGraphics = copy.GetComponentsInChildren<Graphic>(true);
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
            for (int i = 0; i < sourceGraphics.Length; i++)
            {
                copyGraphics[i].color = sourceGraphics[i].color;
                copyGraphics[i].canvasRenderer.SetColor(sourceGraphics[i].canvasRenderer.GetColor());
                if (sourceGraphics[i] is Image sourceImage && copyGraphics[i] is Image copyImage)
                {
                    copyImage.sprite = sourceImage.sprite;
                    copyImage.overrideSprite = sourceImage.overrideSprite;
                }
            }
            KToggle toggle = copy.GetComponent<KToggle>();
            Image recipeBorder = toggle == null ? null : toggle.bgImage ?? toggle.targetGraphic as Image;
            if (recipeBorder == null)
                Debug.LogWarning("[MachineRecipePriority] Could not find the recipe border for the drag preview.");
            else
                AddOpaqueInterior(recipeBorder);
            HierarchyReferences references = copy.GetComponent<HierarchyReferences>();
            if (references != null && references.HasReference("QueueBoxButton"))
            {
                KButton queue = references.TryGetReference<KButton>("QueueBoxButton");
                if (queue == null || queue.bgImage == null)
                    Debug.LogWarning("[MachineRecipePriority] Could not find the queue border for the drag preview.");
                else if (queue.bgImage != recipeBorder)
                    AddOpaqueInterior(queue.bgImage);
            }
        }

        private static void AddOpaqueInterior(Image border)
        {
            RectTransform borderRect = border.rectTransform;
            var holder = new GameObject("OpaqueInteriorBounds", typeof(RectTransform), typeof(LayoutElement));
            RectTransform holderRect = (RectTransform)holder.transform;
            holderRect.SetParent(borderRect.parent, false);
            holderRect.SetSiblingIndex(borderRect.GetSiblingIndex());
            holderRect.anchorMin = borderRect.anchorMin;
            holderRect.anchorMax = borderRect.anchorMax;
            holderRect.pivot = borderRect.pivot;
            holderRect.anchoredPosition3D = borderRect.anchoredPosition3D;
            holderRect.sizeDelta = borderRect.sizeDelta;
            holderRect.localRotation = borderRect.localRotation;
            holderRect.localScale = borderRect.localScale;
            holder.GetComponent<LayoutElement>().ignoreLayout = true;

            var fill = new GameObject("OpaqueInterior", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image));
            RectTransform rect = (RectTransform)fill.transform;
            rect.SetParent(holderRect, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            Sprite sprite = border.overrideSprite != null ? border.overrideSprite : border.sprite;
            Vector4 inset = sprite != null && (border.type == Image.Type.Sliced || border.type == Image.Type.Tiled)
                ? sprite.border / (border.pixelsPerUnit * border.pixelsPerUnitMultiplier) : Vector4.zero;
            Rect bounds = borderRect.rect;
            rect.offsetMin = new Vector2(Mathf.Min(Mathf.Max(2f, inset.x), bounds.width * 0.5f),
                Mathf.Min(Mathf.Max(2f, inset.y), bounds.height * 0.5f));
            rect.offsetMax = new Vector2(-Mathf.Min(Mathf.Max(2f, inset.z), bounds.width * 0.5f),
                -Mathf.Min(Mathf.Max(2f, inset.w), bounds.height * 0.5f));
            Image image = fill.GetComponent<Image>();
            image.color = Color.white;
            image.raycastTarget = false;
        }

        private void RemoveDragPreview()
        {
            if (originalHidden)
            {
                if (rowVisibility != null)
                    rowVisibility.alpha = originalAlpha;
                originalHidden = false;
            }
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
        }

        private void UpdatePointer(PointerEventData eventData)
        {
            pointer = eventData.position;
            eventCamera = eventData.pressEventCamera;
            screen.Reposition(this, pointer, eventCamera);
        }

        private void Update()
        {
            if (!active)
                return;
            if (active && preview != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(previewCanvas, pointer, eventCamera, out Vector2 previewPointer))
            {
                preview.localPosition = previewPointer;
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
