using KSerialization;

namespace SuitDockResupply
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class DockResupply : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private Ref<Equippable> borrowedSuit;

        internal void Track(Equippable suit)
        {
            borrowedSuit = suit == null ? null : new Ref<Equippable>(suit);
            if (suit != null)
                suit.gameObject.AddOrGet<SuitOrigin>().SetDock(this);
        }

        internal void StopTracking()
        {
            borrowedSuit = null;
        }

        internal void Forget(Equippable suit)
        {
            if (IsTracking(suit))
                borrowedSuit = null;
        }

        internal void SuitLost(Equippable suit)
        {
            if (!IsTracking(suit))
                return;

            borrowedSuit = null;
            SuitLocker dock = GetComponent<SuitLocker>();
            if (dock.GetStoredOutfit() == null)
                dock.ConfigRequestSuit();
        }

        private bool IsTracking(Equippable suit)
        {
            KPrefabID prefabId = suit == null ? null : suit.GetComponent<KPrefabID>();
            return borrowedSuit != null && prefabId != null && borrowedSuit.GetId() == prefabId.InstanceID;
        }
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SuitOrigin : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private Ref<DockResupply> dock;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.UnequippedItemEquippable, OnUnequipped);
        }

        internal void SetDock(DockResupply source)
        {
            DockResupply previous = dock == null ? null : dock.Get();
            if (previous != null && previous != source)
                previous.Forget(GetComponent<Equippable>());
            dock = new Ref<DockResupply>(source);
        }

        private void OnUnequipped(object data)
        {
            DockResupply source = dock == null ? null : dock.Get();
            if (source == null || isLoadingScene)
                return;

            Equippable suit = GetComponent<Equippable>();
            if (SuitReturn.InProgress)
                source.Forget(suit);
            else
                source.SuitLost(suit);
        }

        protected override void OnCleanUp()
        {
            DockResupply source = dock == null ? null : dock.Get();
            if (source != null && !isLoadingScene && Game.Instance != null)
                source.SuitLost(GetComponent<Equippable>());
            base.OnCleanUp();
        }
    }
}
