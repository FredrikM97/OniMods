using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using HarmonyLib;

namespace DuplicantPriorityGroups
{
    internal sealed class PriorityGroupDragSource : MonoBehaviour, IBeginDragHandler,
        IDragHandler, IEndDragHandler
    {
        private const float ScrollEdge = 30f;
        private const float ScrollSpeed = 200f;
        private PriorityGroupsScreen owner;
        private CanvasGroup visibility;
        private float originalAlpha;
        private bool originalRaycastState;
        private MinionAssignablesProxy proxy;
        private ScrollRect scroll;
        private RectTransform viewport;
        private Vector2 pointer;
        private Camera eventCamera;
        private PriorityGroupDropTarget highlighted;
        private bool dragging;

        internal void Initialize(PriorityGroupsScreen screen)
        {
            owner = screen;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (dragging || eventData.button != PointerEventData.InputButton.Left)
                return;
            TableRow row = GetComponentInParent<TableRow>();
            IAssignableIdentity identity = row == null ? null : row.GetIdentity();
            if (identity == null)
                return;
            proxy = identity.GetSoleOwner().GetComponent<MinionAssignablesProxy>();
            if (proxy == null || proxy.target == null)
                return;
            visibility = gameObject.AddOrGet<CanvasGroup>();
            originalAlpha = visibility.alpha;
            originalRaycastState = visibility.blocksRaycasts;
            visibility.alpha = originalAlpha * 0.65f;
            visibility.blocksRaycasts = false;
            scroll = GetComponentInParent<ScrollRect>();
            viewport = scroll == null ? null : scroll.viewport ?? (RectTransform)scroll.transform;
            if (scroll != null)
                scroll.StopMovement();
            dragging = true;
            owner.ActiveDrag = this;
            eventData.eligibleForClick = false;
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            pointer = eventData.position;
            eventCamera = eventData.pressEventCamera;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            Restore();
        }

        private void OnDisable()
        {
            Cancel();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Cancel();
        }

        internal void Cancel()
        {
            Restore();
        }

        // Called by the screen each frame, so idle buttons don't each need their own Update.
        internal void Scroll()
        {
            if (!dragging || scroll == null || viewport == null || scroll.content == null)
                return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, pointer,
                eventCamera, out Vector2 position))
                return;
            float direction = ScrollDirection(viewport.rect, position);
            float overflow = scroll.content.rect.height - viewport.rect.height;
            if (direction == 0 || overflow <= 0)
                return;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                direction * ScrollSpeed * Time.unscaledDeltaTime / overflow);
        }

        internal static float ScrollDirection(Rect bounds, Vector2 position)
        {
            if (position.x < bounds.xMin || position.x > bounds.xMax ||
                position.y < bounds.yMin || position.y > bounds.yMax)
                return 0;
            float edge = Mathf.Min(ScrollEdge, bounds.height * 0.5f);
            if (position.y > bounds.yMax - edge)
                return 1;
            if (position.y < bounds.yMin + edge)
                return -1;
            return 0;
        }

        internal bool CanAssign(PriorityGroupsScreen screen)
        {
            return dragging && owner == screen && proxy != null && proxy.target != null;
        }

        internal bool TryAssign(PriorityGroupsScreen screen, string groupId)
        {
            if (!CanAssign(screen))
                return false;
            MinionAssignablesProxy member = proxy;
            // Assignment can collapse or rebuild the source row. Clean up before it does.
            Restore();
            return owner.AssignMember(member, groupId);
        }

        internal void Highlight(PriorityGroupDropTarget target)
        {
            if (highlighted == target)
                return;
            if (highlighted != null)
                highlighted.SetHighlighted(false);
            highlighted = target;
            if (highlighted != null)
                highlighted.SetHighlighted(true);
        }

        internal void ClearHighlight(PriorityGroupDropTarget target)
        {
            if (highlighted == target)
                Highlight(null);
        }

        private void Restore()
        {
            if (!dragging)
                return;
            dragging = false;
            if (owner.ActiveDrag == this)
                owner.ActiveDrag = null;
            Highlight(null);
            if (visibility != null)
            {
                visibility.alpha = originalAlpha;
                visibility.blocksRaycasts = originalRaycastState;
            }
            proxy = null;
            scroll = null;
            viewport = null;
        }

    }

    [HarmonyPatch(typeof(TableScreen), "OnShow")]
    internal static class PriorityGroupDragVisibility
    {
        internal static void Prefix(TableScreen __instance, bool show)
        {
            if (show || !(__instance is JobsTableScreen))
                return;
            // ShowOptimizedKScreen hides canvases without disabling the drag handlers.
            foreach (PriorityGroupDragSource source in
                __instance.GetComponentsInChildren<PriorityGroupDragSource>(true))
                source.Cancel();
            __instance.GetComponent<PriorityGroupsScreen>()?.ScreenHidden();
        }
    }

    internal sealed class PriorityGroupDropTarget : MonoBehaviour, IDropHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        private PriorityGroupsScreen owner;
        private string groupId;
        private GameObject highlight;

        internal void Initialize(PriorityGroupsScreen screen, string id)
        {
            owner = screen;
            groupId = id;
            Graphic background = GetComponent<Graphic>();
            if (background == null)
            {
                background = gameObject.AddComponent<Image>();
                background.color = Color.clear;
            }
            background.raycastTarget = true;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            PriorityGroupDragSource source = DragSource(eventData);
            if (source != null && source.CanAssign(owner))
                source.Highlight(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            PriorityGroupDragSource source = DragSource(eventData);
            if (source != null)
                source.ClearHighlight(this);
        }

        public void OnDrop(PointerEventData eventData)
        {
            PriorityGroupDragSource source = DragSource(eventData);
            if (source != null)
                source.TryAssign(owner, groupId);
            SetHighlighted(false);
        }

        private void OnDisable()
        {
            SetHighlighted(false);
        }

        internal void SetHighlighted(bool value)
        {
            if (value && highlight == null)
            {
                highlight = new GameObject("DropHighlight", typeof(RectTransform), typeof(Image),
                    typeof(LayoutElement));
                highlight.transform.SetParent(transform, false);
                RectTransform rect = (RectTransform)highlight.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                highlight.GetComponent<LayoutElement>().ignoreLayout = true;
                Image image = highlight.GetComponent<Image>();
                image.color = new Color32(70, 180, 220, 75);
                image.raycastTarget = false;
            }
            if (highlight != null)
                highlight.SetActive(value);
        }

        private static PriorityGroupDragSource DragSource(PointerEventData eventData)
        {
            return eventData.pointerDrag == null
                ? null : eventData.pointerDrag.GetComponent<PriorityGroupDragSource>();
        }
    }
}
