using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace TeamDefence.PlayerWeapons
{
    /// <summary>
    /// Reusable player weapon host component. Bridges XRGrabInteractable input, aim laser,
    /// recharge indicator visuals, and optional NGO visual replication to a <see cref="PlayerWeaponDataBase"/> asset.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class PlayerWeaponController : NetworkBehaviour
    {
        private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorProperty = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorProperty = Shader.PropertyToID("_EmissionColor");

        [Header("Weapon Config")]
        [SerializeField] private PlayerWeaponDataBase weaponData;

        [SerializeField] private Transform firePoint;
        [SerializeField] private AudioSource audioSource;

        [Header("Visual Helpers")]
        [SerializeField] private LineRenderer aimLaser;

        [SerializeField] private LineRenderer effectLine;
        [SerializeField] private Renderer chargeIndicatorRenderer;

        private XRGrabInteractable grabInteractable;
        private PlayerWeaponContext context;
        private MaterialPropertyBlock indicatorPropertyBlock;
        private float effectHideRemaining;

        public PlayerWeaponDataBase WeaponData => weaponData;
        public PlayerWeaponContext Context => context;
        private bool IsNetworkActive => NetworkManager.Singleton != null && IsSpawned;

        private void Awake()
        {
            grabInteractable = GetComponent<XRGrabInteractable>();
            if (audioSource == null)
            {
                audioSource = GetComponentInChildren<AudioSource>();
            }

            Transform resolvedFirePoint = firePoint != null ? firePoint : transform;
            Collider[] ownColliders = GetComponentsInChildren<Collider>(true);
            context = new PlayerWeaponContext(resolvedFirePoint, ownColliders, audioSource, effectLine);
            indicatorPropertyBlock = new MaterialPropertyBlock();

            SetLineEnabled(aimLaser, false);
            SetLineEnabled(effectLine, false);
        }

        private void OnEnable()
        {
            grabInteractable.selectEntered.AddListener(HandleSelectEntered);
            grabInteractable.selectExited.AddListener(HandleSelectExited);
            grabInteractable.activated.AddListener(HandleActivated);
            grabInteractable.deactivated.AddListener(HandleDeactivated);
        }

        private void OnDisable()
        {
            grabInteractable.selectEntered.RemoveListener(HandleSelectEntered);
            grabInteractable.selectExited.RemoveListener(HandleSelectExited);
            grabInteractable.activated.RemoveListener(HandleActivated);
            grabInteractable.deactivated.RemoveListener(HandleDeactivated);

            context.IsEquipped = false;
            context.IsTriggerHeld = false;
            SetLineEnabled(aimLaser, false);
            SetLineEnabled(effectLine, false);
        }

        private void Update()
        {
            if (weaponData == null)
            {
                return;
            }

            TickRechargeNotification();
            UpdateChargeIndicator();
            UpdateAimLaser();
            TickActiveVisualEffect();
            TickContinuousFire();
            weaponData.OnTick(context, Time.deltaTime);
        }

        private void HandleSelectEntered(SelectEnterEventArgs args)
        {
            context.IsEquipped = true;
            weaponData?.OnEquipped(context);
        }

        private void HandleSelectExited(SelectExitEventArgs args)
        {
            if (grabInteractable.isSelected)
            {
                return;
            }

            context.IsEquipped = false;
            context.IsTriggerHeld = false;
            SetLineEnabled(aimLaser, false);
            weaponData?.OnUnequipped(context);
        }

        private void HandleActivated(ActivateEventArgs args)
        {
            if (!HasLocalControlAuthority())
            {
                return;
            }

            context.IsTriggerHeld = true;
            TryFireLocal();
        }

        private void HandleDeactivated(DeactivateEventArgs args)
        {
            context.IsTriggerHeld = false;
        }

        public bool TryFireLocal()
        {
            if (weaponData == null || !HasLocalControlAuthority())
            {
                return false;
            }

            context.OwnerClientId = IsNetworkActive ? NetworkManager.Singleton.LocalClientId : 0UL;
            if (!weaponData.TryUse(context, out PlayerWeaponUseResult result) || !result.DidFire)
            {
                return false;
            }

            PlayFireVisuals(result.Origin, result.EndPoint, result.DidHit, playRemoteSound: false);
            if (IsNetworkActive)
            {
                SyncFireVisualsRpc(result.Origin, result.EndPoint, result.DidHit);
            }

            return true;
        }

        [Rpc(SendTo.NotMe)]
        private void SyncFireVisualsRpc(Vector3 origin, Vector3 endPoint, bool didHit)
        {
            PlayFireVisuals(origin, endPoint, didHit, playRemoteSound: true);
        }

        private void PlayFireVisuals(Vector3 origin, Vector3 endPoint, bool didHit, bool playRemoteSound)
        {
            if (weaponData == null)
            {
                return;
            }

            weaponData.ExecuteVisualFeedback(context, origin, endPoint, didHit);
            effectHideRemaining = weaponData.VisualEffectDuration;

            if (playRemoteSound)
            {
                weaponData.PlayFireSound(context);
            }
        }

        private void TickContinuousFire()
        {
            if (weaponData.TriggerMode == PlayerWeaponTriggerMode.HoldContinuous && context.IsTriggerHeld)
            {
                TryFireLocal();
            }
        }

        private void TickRechargeNotification()
        {
            if (context.Cooldown.PollBecameReady(context.CurrentTime))
            {
                weaponData.PlayRechargeReadySound(context);
            }
        }

        private void UpdateChargeIndicator()
        {
            if (chargeIndicatorRenderer == null)
            {
                return;
            }

            float progress = context.Cooldown.GetChargeProgress(context.CurrentTime);
            bool ready = progress >= 1f;
            Color baseColor = ready
                ? weaponData.ReadyIndicatorColor
                : Color.Lerp(weaponData.ChargingIndicatorColor, weaponData.ReadyIndicatorColor, progress * 0.45f);
            Color emission = baseColor * weaponData.IndicatorEmissionIntensity;

            chargeIndicatorRenderer.GetPropertyBlock(indicatorPropertyBlock);
            indicatorPropertyBlock.SetColor(BaseColorProperty, baseColor);
            indicatorPropertyBlock.SetColor(LegacyColorProperty, baseColor);
            indicatorPropertyBlock.SetColor(EmissionColorProperty, emission);
            chargeIndicatorRenderer.SetPropertyBlock(indicatorPropertyBlock);
        }

        private void UpdateAimLaser()
        {
            if (aimLaser == null)
            {
                return;
            }

            bool show = weaponData.ShowAimLaserWhenHeld && grabInteractable.isSelected && HasLocalControlAuthority();
            if (!show)
            {
                SetLineEnabled(aimLaser, false);
                return;
            }

            Vector3 start = context.FirePoint.position;
            Vector3 end = weaponData.ResolveAimEndPoint(context);
            aimLaser.positionCount = 2;
            aimLaser.SetPosition(0, start);
            aimLaser.SetPosition(1, end);
            SetLineEnabled(aimLaser, true);
        }

        private void TickActiveVisualEffect()
        {
            if (effectHideRemaining <= 0f)
            {
                return;
            }

            effectHideRemaining -= Time.deltaTime;
            if (effectHideRemaining <= 0f)
            {
                SetLineEnabled(effectLine, false);
            }
        }

        private bool HasLocalControlAuthority()
        {
            return !IsNetworkActive || IsOwner;
        }

        private static void SetLineEnabled(LineRenderer line, bool isEnabled)
        {
            if (line != null && line.enabled != isEnabled)
            {
                line.enabled = isEnabled;
            }
        }
    }
}
