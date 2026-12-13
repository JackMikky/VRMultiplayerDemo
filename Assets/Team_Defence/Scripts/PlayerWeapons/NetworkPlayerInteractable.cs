using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using XRMultiplayer;

namespace TeamDefence.PlayerWeapons
{
    /// <summary>
    /// Dual-mode networked physics interactable for player weapons.
    /// Runs cleanly in standalone offline scenes (when NetworkManager is absent or unspawned)
    /// while preserving full NGO ownership transfer and grab-locking once spawned in multiplayer.
    /// </summary>
    public class NetworkPlayerInteractable : NetworkPhysicsInteractable
    {
        public bool IsNetworkActive => NetworkManager.Singleton != null && IsSpawned;

        public override void OnHoverEnterLocal(BaseInteractionEventArgs args)
        {
            if (!IsNetworkActive)
            {
                if (m_IgnoreSocketSelectedCallback && args.interactorObject.transform.GetComponent<XRSocketInteractor>() != null)
                {
                    return;
                }

                Hovered(true);
                return;
            }

            base.OnHoverEnterLocal(args);
        }

        public override void OnHoverExitLocal(BaseInteractionEventArgs args)
        {
            if (!IsNetworkActive)
            {
                Hovered(false);
                return;
            }

            base.OnHoverExitLocal(args);
        }

        public override void OnSelectEnteredLocal(BaseInteractionEventArgs args)
        {
            if (!IsNetworkActive)
            {
                if (m_IgnoreSocketSelectedCallback && args.interactorObject.transform.GetComponent<XRSocketInteractor>() != null)
                {
                    return;
                }

                Selected(true);
                return;
            }

            base.OnSelectEnteredLocal(args);
        }

        public override void OnSelectExitedLocal(BaseInteractionEventArgs args)
        {
            if (!IsNetworkActive)
            {
                if (m_IgnoreSocketSelectedCallback && args.interactorObject.transform.GetComponent<XRSocketInteractor>() != null)
                {
                    return;
                }

                if (m_BaseInteractable != null && m_BaseInteractable.isSelected)
                {
                    return;
                }

                Selected(false);
                RestoreOfflinePhysicsOnRelease();
                return;
            }

            base.OnSelectExitedLocal(args);
        }

        public override void OnActivateLocal(BaseInteractionEventArgs args)
        {
            if (!IsNetworkActive)
            {
                Activated(true);
                return;
            }

            base.OnActivateLocal(args);
        }

        public override void OnDeactivateLocal(BaseInteractionEventArgs args)
        {
            if (!IsNetworkActive)
            {
                Activated(false);
                return;
            }

            base.OnDeactivateLocal(args);
        }

        private void RestoreOfflinePhysicsOnRelease()
        {
            if (m_Rigidbody == null || !(m_BaseInteractable is XRGrabInteractable grab))
            {
                return;
            }

            if (grab.movementType == XRBaseInteractable.MovementType.VelocityTracking || grab.throwOnDetach)
            {
                m_Rigidbody.isKinematic = false;
            }
        }
    }
}

