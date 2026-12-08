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
        private int startIndex;

        internal void Initialize(ComplexFabricator fabricator, List<GameObject> entries,
            Dictionary<GameObject, List<ComplexRecipe>> categories)
        {
            dragging = null;
            target = fabricator;
            toggles = entries;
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
            startIndex = toggles.IndexOf(row.gameObject);
            return true;
        }

        internal void Reposition(RecipePriorityRow row, Vector2 pointer, Camera camera)
        {
            if (dragging != row)
                return;
            RectTransform list = (RectTransform)row.transform.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(list, pointer, camera, out Vector2 position))
                return;
            bool grid = list.GetComponent<GridLayoutGroup>() != null;
            int index = 0;
            foreach (GameObject entry in toggles)
            {
                if (entry == row.gameObject)
                    continue;
                RectTransform rect = (RectTransform)entry.transform;
                Vector3 center = list.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                bool sameLine = grid && Mathf.Abs(position.y - center.y) < rect.rect.height * 0.5f;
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
        private Vector2 pointer;
        private Camera eventCamera;
        private bool active;

        internal void Initialize(RecipePriorityScreen owner)
        {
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
            UpdatePointer(eventData);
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
            screen.EndDrag(this, true);
        }

        private void OnDisable()
        {
            if (active)
            {
                active = false;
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
