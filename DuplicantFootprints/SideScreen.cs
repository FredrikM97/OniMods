using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;

namespace DuplicantFootprints
{
    internal sealed class SideScreen : SideScreenContent
    {
        private MinionIdentity target;
        private GameObject content;

        internal static void Register(DetailsScreen screen, List<DetailsScreen.SideScreenRef> sideScreens)
        {
            if (sideScreens.Exists(reference => reference.screenPrefab is SideScreen))
                return;
            DetailsScreen.SideScreenRef template = sideScreens.Find(reference =>
                reference.screenPrefab is SingleCheckboxSideScreen);
            if (template == null)
                throw new InvalidOperationException("[DuplicantFootprints] Cannot find a details-screen layout template.");

            var container = new GameObject("DuplicantFootprintsSideScreenPrefab");
            container.SetActive(false);
            container.transform.SetParent(screen.transform, false);
            GameObject prefab = new PPanel("DuplicantFootprintsSideScreen")
            {
                FlexSize = new Vector2(1, 0)
            }.Build();
            prefab.transform.SetParent(container.transform, false);
            sideScreens.Add(new DetailsScreen.SideScreenRef
            {
                name = ModStrings.Title,
                screenPrefab = prefab.AddComponent<SideScreen>(),
                offset = template.offset,
                tab = DetailsScreen.SidescreenTabTypes.Errands
            });
        }

        public override bool IsValidForTarget(GameObject candidate)
        {
            return candidate != null && candidate.GetComponent<MinionIdentity>() != null;
        }

        public override void SetTarget(GameObject candidate)
        {
            target = candidate.GetComponent<MinionIdentity>();
            if (content != null)
                return;
            content = new PButton("ViewDuplicantFootprints")
            {
                Text = "View footprints",
                ToolTip = "Open Duplicant Footprints and pin this Duplicant. Does not move the camera.",
                FlexSize = new Vector2(1, 0),
                OnClick = go =>
                {
                    if (target != null)
                        Overlay.Instance.Inspect(target);
                }
            }.SetKleiBlueStyle().Build();
            content.transform.SetParent(transform, false);
        }

        public override void ClearTarget()
        {
            target = null;
            base.ClearTarget();
        }

        public override string GetTitle() => ModStrings.Title;
        public override int GetSideScreenSortOrder() => int.MinValue;
    }
}
