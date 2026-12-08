using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MachineRecipePriority
{
    internal sealed class PrioritySideScreen : SideScreenContent
    {
        private ComplexFabricator target;
        private int ordersSubscription = -1;
        private int completedSubscription = -1;
        private GameObject content;
        private readonly List<string> displayedRecipes = new List<string>();
        private RecipePriorityRow dragging;

        internal static void Register(DetailsScreen screen, List<DetailsScreen.SideScreenRef> sideScreens)
        {
            if (sideScreens.Exists(reference => reference.screenPrefab is PrioritySideScreen))
                return;
            DetailsScreen.SideScreenRef template = sideScreens.Find(reference =>
                reference.screenPrefab is ComplexFabricatorSideScreen);
            if (template == null)
                throw new InvalidOperationException("[MachineRecipePriority] Cannot find the fabricator side screen.");

            var container = new GameObject("MachineRecipePriorityPrefab");
            container.SetActive(false);
            container.transform.SetParent(screen.transform, false);
            GameObject prefab = new PPanel("MachineRecipePriority")
            {
                FlexSize = new Vector2(1, 0)
            }.Build();
            prefab.transform.SetParent(container.transform, false);
            sideScreens.Add(new DetailsScreen.SideScreenRef
            {
                name = ModStrings.UI.TITLE,
                screenPrefab = prefab.AddComponent<PrioritySideScreen>(),
                offset = template.offset,
                tab = template.tab
            });
        }

        public override bool IsValidForTarget(GameObject candidate)
        {
            return candidate != null && candidate.GetComponent<RecipePriority>() != null;
        }

        public override void SetTarget(GameObject candidate)
        {
            Detach();
            target = candidate.GetComponent<ComplexFabricator>();
            ordersSubscription = Subscribe(target.gameObject, (int)GameHashes.FabricatorOrdersUpdated, OnOrdersUpdated);
            completedSubscription = Subscribe(target.gameObject, (int)GameHashes.FabricatorOrderCompleted, OnOrdersUpdated);
            Refresh(true);
        }

        public override void ClearTarget()
        {
            Detach();
            base.ClearTarget();
        }

        protected override void OnCmpDisable()
        {
            Detach();
            base.OnCmpDisable();
        }

        protected override void OnCleanUp()
        {
            Detach();
            base.OnCleanUp();
        }

        public override string GetTitle() => ModStrings.UI.TITLE;
        public override int GetSideScreenSortOrder() => int.MinValue;

        private void Detach()
        {
            dragging = null;
            if (target != null)
            {
                if (ordersSubscription >= 0)
                    Unsubscribe(target.gameObject, ref ordersSubscription);
                if (completedSubscription >= 0)
                    Unsubscribe(target.gameObject, ref completedSubscription);
            }
            target = null;
        }

        private void OnOrdersUpdated(object data)
        {
            Refresh(false);
        }

        private void Refresh(bool force)
        {
            if (target == null || dragging != null)
                return;
            RecipePriority priority = target.GetComponent<RecipePriority>();
            List<ComplexRecipe> recipes = priority.QueuedRecipes(target);
            bool same = !force && displayedRecipes.Count == recipes.Count;
            for (int i = 0; same && i < recipes.Count; i++)
                same = displayedRecipes[i] == recipes[i].id;
            if (same)
                return;

            displayedRecipes.Clear();
            var list = new PPanel("RecipePriorityList")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 3,
                FlexSize = new Vector2(1, 0)
            };
            foreach (ComplexRecipe recipe in recipes)
            {
                displayedRecipes.Add(recipe.id);
                string id = recipe.id;
                var ingredients = new List<string>();
                foreach (ComplexRecipe.RecipeElement ingredient in recipe.ingredients)
                    ingredients.Add(ingredient.material.ProperName());
                string name = recipe.GetUIName(false) + " (" + string.Join(", ", ingredients) + ")";
                var label = new PLabel("RecipeName")
                {
                    Text = name,
                    TextAlignment = TextAnchor.MiddleLeft,
                    TextStyle = PUITuning.Fonts.TextDarkStyle,
                    FlexSize = new Vector2(1, 0)
                };
                list.AddChild(new PPanel("RecipePriorityRow")
                {
                    Direction = PanelDirection.Horizontal,
                    Alignment = TextAnchor.MiddleLeft,
                    FlexSize = new Vector2(1, 0)
                }.AddChild(label).AddOnRealize(go =>
                {
                    Image background = go.AddComponent<Image>();
                    background.color = Color.clear;
                    RecipePriorityRow row = go.AddComponent<RecipePriorityRow>();
                    row.Initialize(this, id, background);
                    LayoutElement layout = go.AddComponent<LayoutElement>();
                    layout.minHeight = 28;
                    layout.layoutPriority = 2;
                }));
            }

            var panel = new PPanel("RecipePriorityContent")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Margin = new RectOffset(8, 8, 6, 6),
                Spacing = 4,
                FlexSize = new Vector2(1, 0)
            };
            panel.AddChild(new PLabel("RecipePriorityHint")
            {
                Text = recipes.Count == 0 ? ModStrings.UI.EMPTY : ModStrings.UI.HINT,
                TextStyle = PUITuning.Fonts.TextDarkStyle,
                FlexSize = new Vector2(1, 0)
            });
            if (recipes.Count > 0)
            {
                panel.AddChild(new PScrollPane("RecipePriorityScroll")
                {
                    Child = list,
                    ScrollVertical = true,
                    TrackSize = 12,
                    FlexSize = new Vector2(1, 0)
                }.AddOnRealize(go =>
                {
                    LayoutElement layout = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
                    layout.minHeight = Math.Min(recipes.Count * 38, 190);
                    layout.preferredHeight = layout.minHeight;
                    layout.layoutPriority = 2;
                    ScrollRect scroll = go.GetComponent<ScrollRect>();
                    if (scroll == null || scroll.viewport == null)
                        throw new InvalidOperationException("[MachineRecipePriority] Recipe list has no scroll viewport.");
                    if (scroll.viewport.GetComponent<RectMask2D>() == null)
                        scroll.viewport.gameObject.AddComponent<RectMask2D>();
                }));
            }

            GameObject previous = content;
            content = panel.Build();
            content.transform.SetParent(transform, false);
            if (previous != null)
            {
                previous.SetActive(false);
                Destroy(previous);
            }
        }

        internal bool BeginDrag(RecipePriorityRow row)
        {
            if (target == null || dragging != null)
                return false;
            dragging = row;
            return true;
        }

        internal void EndDrag(RecipePriorityRow row, string id, int destinationIndex)
        {
            if (dragging != row)
                return;
            dragging = null;
            if (target != null)
            {
                RecipePriority priority = target.GetComponent<RecipePriority>();
                List<ComplexRecipe> current = priority.QueuedRecipes(target);
                bool unchanged = current.Count == displayedRecipes.Count;
                for (int i = 0; unchanged && i < current.Count; i++)
                    unchanged = current[i].id == displayedRecipes[i];
                if (unchanged)
                {
                    priority.Move(target, id, destinationIndex);
                    displayedRecipes.Clear();
                    foreach (ComplexRecipe recipe in priority.QueuedRecipes(target))
                        displayedRecipes.Add(recipe.id);
                    return;
                }
            }
            Refresh(true);
        }
    }

    internal sealed class RecipePriorityRow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float ScrollEdge = 30f;
        private const float ScrollSpeed = 180f;
        private PrioritySideScreen screen;
        private string recipeId;
        private Image background;
        private RectTransform list;
        private ScrollRect scroll;
        private Vector2 pointer;
        private Camera eventCamera;
        private bool active;

        internal void Initialize(PrioritySideScreen owner, string id, Image image)
        {
            screen = owner;
            recipeId = id;
            background = image;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !screen.BeginDrag(this))
                return;
            active = true;
            list = (RectTransform)transform.parent;
            scroll = GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.viewport == null)
                throw new InvalidOperationException("[MachineRecipePriority] Recipe row has no scroll viewport.");
            background.color = new Color(0.15f, 0.4f, 0.65f, 0.22f);
            UpdatePointer(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (active)
                UpdatePointer(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!active)
                return;
            active = false;
            background.color = Color.clear;
            screen.EndDrag(this, recipeId, transform.GetSiblingIndex());
        }

        private void UpdatePointer(PointerEventData eventData)
        {
            pointer = eventData.position;
            eventCamera = eventData.pressEventCamera;
            Reposition();
        }

        private void Update()
        {
            if (!active || scroll == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(scroll.viewport, pointer, eventCamera, out Vector2 position))
                return;
            Rect bounds = scroll.viewport.rect;
            float direction = position.y > bounds.yMax - ScrollEdge ? 1f :
                position.y < bounds.yMin + ScrollEdge ? -1f : 0f;
            float range = list.rect.height - bounds.height;
            if (direction == 0f || range <= 0f)
                return;
            float previous = scroll.verticalNormalizedPosition;
            scroll.verticalNormalizedPosition = Mathf.Clamp01(previous + direction * ScrollSpeed * Time.unscaledDeltaTime / range);
            if (previous != scroll.verticalNormalizedPosition)
                Reposition();
        }

        private void Reposition()
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(list, pointer, eventCamera, out Vector2 position))
                return;
            int index = 0;
            foreach (Transform child in list)
            {
                if (child == transform)
                    continue;
                RectTransform rect = (RectTransform)child;
                float center = list.InverseTransformPoint(rect.TransformPoint(rect.rect.center)).y;
                if (position.y < center)
                    index++;
            }
            if (index == transform.GetSiblingIndex())
                return;
            transform.SetSiblingIndex(index);
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
        }
    }
}
