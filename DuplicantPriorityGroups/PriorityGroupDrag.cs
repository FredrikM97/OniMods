using System;
using System.Collections.Generic;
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
        private const float Lift = 1.04f;
        private const float FadedAlpha = 0.35f;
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
        private RectTransform preview;
        private RectTransform previewCanvas;
        private Vector2 grabOffset;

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
            scroll = GetComponentInParent<ScrollRect>();
            viewport = scroll == null ? null : scroll.viewport ?? (RectTransform)scroll.transform;
            if (scroll != null)
                scroll.StopMovement();
            dragging = true;
            owner.Pick(null);
            owner.ActiveDrag = this;
            eventData.eligibleForClick = false;
            // Copy the row before fading it, so the copy keeps full colour.
            CreatePreview(row, identity, eventData);
            visibility = row.gameObject.AddOrGet<CanvasGroup>();
            originalAlpha = visibility.alpha;
            originalRaycastState = visibility.blocksRaycasts;
            visibility.alpha = originalAlpha * FadedAlpha;
            visibility.blocksRaycasts = false;
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            pointer = eventData.position;
            eventCamera = eventData.pressEventCamera;
            if (preview != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(previewCanvas, pointer,
                eventCamera, out Vector2 local))
                preview.localPosition = new Vector3(local.x - grabOffset.x, local.y - grabOffset.y, 0);
        }

        // A lifted copy of the row follows the cursor, like dragging a recipe in a machine's queue.
        private void CreatePreview(TableRow row, IAssignableIdentity identity, PointerEventData eventData)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            var source = (RectTransform)row.transform;
            if (canvas == null || !(canvas.rootCanvas.transform is RectTransform canvasRect) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(source, eventData.position,
                    eventData.pressEventCamera, out Vector2 grab))
            {
                Debug.LogWarning("Duplicant Priority Groups: could not create the drag preview.");
                return;
            }
            var container = new GameObject("PriorityGroupDragPreview", typeof(RectTransform),
                typeof(CanvasGroup), typeof(Image));
            container.SetActive(false);
            preview = (RectTransform)container.transform;
            previewCanvas = canvasRect;
            preview.SetParent(canvasRect, false);
            preview.SetAsLastSibling();
            preview.anchorMin = preview.anchorMax = new Vector2(0.5f, 0.5f);
            preview.pivot = source.pivot;
            Rect bounds = source.rect;
            preview.sizeDelta = new Vector2(bounds.width, bounds.height);
            Vector3 sourceScale = source.lossyScale;
            Vector3 canvasScale = canvasRect.lossyScale;
            var scale = new Vector3(sourceScale.x / canvasScale.x * Lift, sourceScale.y / canvasScale.y * Lift, 1);
            preview.localScale = scale;
            grabOffset = new Vector2(grab.x * scale.x, grab.y * scale.y);
            CanvasGroup group = container.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            Image background = container.GetComponent<Image>();
            background.color = PriorityGroupsScreen.GroupRowColor;
            background.raycastTarget = false;

            // The copy is made under an inactive parent, so none of its game components start up.
            GameObject copy = Instantiate(row.gameObject, preview, false);
            Graphic[] sourceGraphics = row.GetComponentsInChildren<Graphic>(true);
            Graphic[] copyGraphics = copy.GetComponentsInChildren<Graphic>(true);
            foreach (Behaviour component in copy.GetComponentsInChildren<Behaviour>(true))
            {
                if (component is Graphic graphic)
                    graphic.raycastTarget = false;
                else if (!(component is BaseMeshEffect) && !(component is Mask) && !(component is RectMask2D))
                    component.enabled = false;
            }
            var copyRect = (RectTransform)copy.transform;
            copyRect.anchorMin = Vector2.zero;
            copyRect.anchorMax = Vector2.one;
            copyRect.offsetMin = copyRect.offsetMax = Vector2.zero;
            copyRect.localScale = Vector3.one;
            for (int i = 0; i < sourceGraphics.Length && i < copyGraphics.Length; i++)
            {
                copyGraphics[i].color = sourceGraphics[i].color;
                copyGraphics[i].canvasRenderer.SetColor(sourceGraphics[i].canvasRenderer.GetColor());
                if (sourceGraphics[i] is Image sourceImage && copyGraphics[i] is Image copyImage)
                {
                    copyImage.sprite = sourceImage.sprite;
                    copyImage.overrideSprite = sourceImage.overrideSprite;
                }
            }
            // The live portrait animation can't be copied, so the copy gets a fresh portrait.
            GameObject sourcePortrait = owner.PortraitWidget(row);
            var copiedPortrait = (RectTransform)Matching(source, copyRect, sourcePortrait == null
                ? null : sourcePortrait.transform);
            if (copiedPortrait != null)
                copiedPortrait.gameObject.SetActive(false);
            container.SetActive(true);
            if (copiedPortrait == null)
                return;
            GameObject portrait = owner.CreatePortrait(copiedPortrait.parent.gameObject, identity);
            if (portrait == null)
                return;
            var portraitRect = (RectTransform)portrait.transform;
            portraitRect.SetSiblingIndex(copiedPortrait.GetSiblingIndex() + 1);
            portraitRect.anchorMin = copiedPortrait.anchorMin;
            portraitRect.anchorMax = copiedPortrait.anchorMax;
            portraitRect.pivot = copiedPortrait.pivot;
            portraitRect.sizeDelta = copiedPortrait.sizeDelta;
            portraitRect.anchoredPosition = copiedPortrait.anchoredPosition;
            portrait.AddOrGet<LayoutElement>().ignoreLayout = true;
        }

        // Finds the copy of target inside copyRoot, following the same child positions.
        private static Transform Matching(Transform sourceRoot, Transform copyRoot, Transform target)
        {
            if (target == null)
                return null;
            var path = new List<int>();
            for (Transform node = target; node != sourceRoot; node = node.parent)
            {
                if (node == null)
                    return null;
                path.Add(node.GetSiblingIndex());
            }
            Transform match = copyRoot;
            for (int i = path.Count - 1; i >= 0; i--)
                match = match.GetChild(path[i]);
            return match;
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
            if (preview != null)
            {
                preview.gameObject.SetActive(false);
                Destroy(preview.gameObject);
                preview = null;
                previewCanvas = null;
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
        private Func<string> groupId;
        private TableRow memberRow;
        private GameObject highlight;

        internal string GroupId => groupId();

        internal void Initialize(PriorityGroupsScreen screen, string id)
        {
            owner = screen;
            groupId = () => id;
            Graphic background = GetComponent<Graphic>();
            if (background == null)
            {
                background = gameObject.AddComponent<Image>();
                background.color = Color.clear;
            }
            background.raycastTarget = true;
        }

        // Duplicant rows accept drops for the group they are in and light up that group's header.
        internal void InitializeMember(PriorityGroupsScreen screen, TableRow row)
        {
            owner = screen;
            groupId = () => owner.GroupIdOf(row);
            memberRow = row;
        }

        private PriorityGroupDropTarget Shown()
        {
            return memberRow != null ? owner.HeaderTargetFor(memberRow) ?? this : this;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            PriorityGroupDragSource source = DragSource(eventData);
            if (source != null && source.CanAssign(owner))
                source.Highlight(Shown());
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            PriorityGroupDragSource source = DragSource(eventData);
            if (source != null)
                source.ClearHighlight(Shown());
        }

        public void OnDrop(PointerEventData eventData)
        {
            PriorityGroupDragSource source = DragSource(eventData);
            if (source != null)
                source.TryAssign(owner, GroupId);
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
