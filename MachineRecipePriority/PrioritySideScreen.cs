using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;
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
        private bool displayedCustomized;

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
            if (target == null)
                return;
            RecipePriority priority = target.GetComponent<RecipePriority>();
            List<ComplexRecipe> recipes = priority.QueuedRecipes(target);
            bool same = !force && displayedCustomized == priority.IsCustomized &&
                displayedRecipes.Count == recipes.Count;
            for (int i = 0; same && i < recipes.Count; i++)
                same = displayedRecipes[i] == recipes[i].id;
            if (same)
                return;

            displayedRecipes.Clear();
            displayedCustomized = priority.IsCustomized;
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
                var up = new PButton("MoveUp")
                {
                    Text = "↑",
                    ToolTip = ModStrings.UI.UP,
                    OnClick = _ => Move(id, -1)
                }.SetKleiBlueStyle();
                var down = new PButton("MoveDown")
                {
                    Text = "↓",
                    ToolTip = ModStrings.UI.DOWN,
                    OnClick = _ => Move(id, 1)
                }.SetKleiBlueStyle();
                list.AddChild(new PPanel("RecipePriorityRow")
                {
                    Direction = PanelDirection.Horizontal,
                    Alignment = TextAnchor.MiddleLeft,
                    Spacing = 3,
                    FlexSize = new Vector2(1, 0)
                }.AddChild(label).AddChild(up).AddChild(down));
            }

            var panel = new PPanel("RecipePriorityContent")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Margin = new RectOffset(8, 8, 6, 6),
                Spacing = 4,
                FlexSize = new Vector2(1, 0)
            };
            if (recipes.Count == 0 || !priority.IsCustomized)
            {
                panel.AddChild(new PLabel("RecipePriorityHint")
                {
                    Text = recipes.Count == 0 ? ModStrings.UI.EMPTY : ModStrings.UI.DEFAULT,
                    TextStyle = PUITuning.Fonts.TextDarkStyle,
                    FlexSize = new Vector2(1, 0)
                });
            }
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

        private void Move(string id, int direction)
        {
            if (target == null)
                return;
            target.GetComponent<RecipePriority>().Move(target, id, direction);
            Refresh(true);
        }
    }
}
