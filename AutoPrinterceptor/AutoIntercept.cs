using System;
using KSerialization;

namespace AutoPrinterceptor
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class AutoIntercept : KMonoBehaviour, ISaveLoadable, ISim1000ms
    {
        private enum InterceptState
        {
            Initializing,
            Disabled,
            Locked,
            Inoperational,
            Full,
            Choosing,
            Waiting,
            Ready
        }

        [Serialize]
        private bool enabledForPrinterceptor = true;

        private static StatusItem automationStatus;
        private KSelectable selectable;
        private Guid statusHandle;
        private InterceptState state;

        internal static bool SuppressDeselect { get; private set; }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenu);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            selectable = GetComponent<KSelectable>();
            if (selectable == null)
                throw new InvalidOperationException("[AutoPrinterceptor] Printerceptor selection component is missing.");

            if (automationStatus == null)
            {
                automationStatus = new StatusItem("AutoPrinterceptor", ModStrings.STATUS.NAME,
                    ModStrings.STATUS.TOOLTIP,
                    "", StatusItem.IconType.Info, NotificationType.Neutral, false,
                    OverlayModes.None.ID, showWorldIcon: false,
                    resolve_string_callback: ResolveStatus);
                automationStatus.resolveTooltipCallback = ResolveStatus;
            }
            RefreshStatus(gameObject.GetSMI<HijackedHeadquarters.Instance>());
        }

        protected override void OnCleanUp()
        {
            if (selectable != null && statusHandle != Guid.Empty)
                statusHandle = selectable.RemoveStatusItem(statusHandle);
            base.OnCleanUp();
        }

        private static string ResolveStatus(string text, object data)
        {
            return text.Replace("{State}", ((AutoIntercept)data).StatusText);
        }

        private string StatusText
        {
            get
            {
                switch (state)
                {
                    case InterceptState.Disabled:
                        return ModStrings.STATUS.DISABLED;
                    case InterceptState.Locked:
                        return ModStrings.STATUS.LOCKED;
                    case InterceptState.Inoperational:
                        return ModStrings.STATUS.INOPERATIONAL;
                    case InterceptState.Full:
                        return ModStrings.STATUS.FULL;
                    case InterceptState.Choosing:
                        return ModStrings.STATUS.CHOOSING;
                    case InterceptState.Waiting:
                        return ModStrings.STATUS.WAITING;
                    case InterceptState.Ready:
                        return ModStrings.STATUS.READY;
                    default:
                        return ModStrings.STATUS.INITIALIZING;
                }
            }
        }

        private void OnRefreshUserMenu(object data)
        {
            Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
                iconName: "action_building_disabled",
                text: enabledForPrinterceptor ? ModStrings.MENU.DISABLE : ModStrings.MENU.ENABLE,
                on_click: Toggle,
                tooltipText: enabledForPrinterceptor
                    ? ModStrings.MENU.DISABLE_TOOLTIP
                    : ModStrings.MENU.ENABLE_TOOLTIP));
        }

        private void Toggle()
        {
            enabledForPrinterceptor = !enabledForPrinterceptor;
            RefreshStatus(gameObject.GetSMI<HijackedHeadquarters.Instance>());
        }

        private InterceptState GetState(HijackedHeadquarters.Instance smi)
        {
            if (!enabledForPrinterceptor)
                return InterceptState.Disabled;
            if (smi == null || Immigration.Instance == null || ImmigrantScreen.instance == null)
                return InterceptState.Initializing;
            if (!smi.sm.passcodeUnlocked.Get(smi))
                return InterceptState.Locked;
            if (!smi.IsInsideState(smi.sm.operational))
                return InterceptState.Inoperational;
            if (smi.sm.interceptCharges.Get(smi) >= HijackedHeadquarters.MAX_INTERCEPT_CHARGES)
                return InterceptState.Full;
            if (ImmigrantScreen.instance.IsScreenActive())
                return InterceptState.Choosing;
            return Immigration.Instance.ImmigrantsAvailable ? InterceptState.Ready : InterceptState.Waiting;
        }

        private void RefreshStatus(HijackedHeadquarters.Instance smi)
        {
            InterceptState next = GetState(smi);
            if (state == next && statusHandle != Guid.Empty)
                return;

            state = next;
            statusHandle = selectable.ReplaceStatusItem(statusHandle, automationStatus, this);
        }

        public void Sim1000ms(float dt)
        {
            HijackedHeadquarters.Instance smi = gameObject.GetSMI<HijackedHeadquarters.Instance>();
            RefreshStatus(smi);
            if (state != InterceptState.Ready)
                return;

            SuppressDeselect = true;
            try
            {
                smi.Intercept();
            }
            finally
            {
                SuppressDeselect = false;
            }
            RefreshStatus(smi);
        }
    }
}
