using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal static class SuitNetworkPortrait
    {
        internal static CrewPortrait GetPrefab()
        {
            GameObject prefab = Assets.UIPrefabs.TableScreenWidgets.MinionPortrait;
            CrewPortrait portrait = prefab == null ? null : prefab.GetComponent<CrewPortrait>();
            if (portrait == null)
                Debug.LogError("Suit Groups could not find ONI's duplicant portrait prefab.");
            return portrait;
        }

        internal static CrewPortrait Create(CrewPortrait prefab, GameObject parent, MinionAssignablesProxy identity)
        {
            CrewPortrait portrait = Util.KInstantiateUI<CrewPortrait>(prefab.gameObject, parent, true);
            portrait.useLabels = false;
            if (portrait.duplicantName != null)
                portrait.duplicantName.gameObject.SetActive(false);
            if (portrait.duplicantJob != null)
                portrait.duplicantJob.gameObject.SetActive(false);
            if (portrait.subTitle != null)
                portrait.subTitle.gameObject.SetActive(false);
            portrait.SetIdentityObject(identity, false);
            portrait.SetAlpha(1f);
            foreach (Graphic graphic in portrait.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            return portrait;
        }
    }
}
