using UnityEngine;

namespace TeamDefence.PlayerWeapons
{
    /// <summary>
    /// Base ScriptableObject strategy for all player-held weapons.
    /// Stores read-only configuration only; per-instance mutable state lives in <see cref="PlayerWeaponContext"/>.
    /// </summary>
    public abstract class PlayerWeaponDataBase : ScriptableObject
    {
        [Header("General")]
        [SerializeField] private string weaponName = "Player Weapon";

        [TextArea(2, 4)]
        [SerializeField] private string description;

        [SerializeField] private PlayerWeaponTriggerMode triggerMode = PlayerWeaponTriggerMode.SinglePress;

        [Tooltip("Delay in seconds required to recharge before the next shot.")]
        [SerializeField, Min(0f)] private float cooldownSeconds = 3.0f;

        [Tooltip("Maximum effective distance in meters.")]
        [SerializeField, Min(0.1f)] private float maxRange = 15.0f;

        [Header("Aim Assist")]
        [SerializeField] private bool showAimLaserWhenHeld = true;

        [SerializeField, Min(0.1f)] private float aimLaserMaxDistance = 3.0f;

        [Header("Charge Indicator")]
        [SerializeField] private Color readyIndicatorColor = new Color(0.1f, 0.95f, 0.75f, 1f);

        [SerializeField] private Color chargingIndicatorColor = new Color(1.0f, 0.3f, 0.08f, 1f);

        [SerializeField, Min(0f)] private float indicatorEmissionIntensity = 2.0f;

        [Header("Audio")]
        [SerializeField] private AudioClip[] fireClips;

        [SerializeField] private AudioClip[] cooldownBlockedClip;

        [SerializeField] private AudioClip rechargeReadyClip;

        public string WeaponName => weaponName;
        public string Description => description;
        public PlayerWeaponTriggerMode TriggerMode => triggerMode;
        public float CooldownSeconds => cooldownSeconds;
        public float MaxRange => maxRange;
        public bool ShowAimLaserWhenHeld => showAimLaserWhenHeld;
        public float AimLaserMaxDistance => aimLaserMaxDistance;
        public Color ReadyIndicatorColor => readyIndicatorColor;
        public Color ChargingIndicatorColor => chargingIndicatorColor;
        public float IndicatorEmissionIntensity => indicatorEmissionIntensity;

        public virtual float VisualEffectDuration => 0.12f;

        public virtual bool CanUse(PlayerWeaponContext context)
        {
            return context != null
                && context.FirePoint != null
                && context.Cooldown.IsReady(context.CurrentTime);
        }

        public bool TryUse(PlayerWeaponContext context, out PlayerWeaponUseResult result)
        {
            if (!CanUse(context) || !context.Cooldown.TryConsume(context.CurrentTime, cooldownSeconds))
            {
                PlayRandomClip(context, cooldownBlockedClip);
                result = PlayerWeaponUseResult.Blocked();
                return false;
            }

            result = PerformUse(context);
            if (result.DidFire)
            {
                PlayRandomClip(context, fireClips);
            }

            return result.DidFire;
        }

        protected abstract PlayerWeaponUseResult PerformUse(PlayerWeaponContext context);

        public virtual void ExecuteVisualFeedback(PlayerWeaponContext context, Vector3 origin, Vector3 endPoint, bool didHit)
        {
        }

        public virtual Vector3 ResolveAimEndPoint(PlayerWeaponContext context)
        {
            if (context == null || context.FirePoint == null)
            {
                return Vector3.zero;
            }

            float aimDist = Mathf.Min(aimLaserMaxDistance, maxRange);
            return context.FirePoint.position + context.FirePoint.forward * aimDist;
        }

        public virtual void OnEquipped(PlayerWeaponContext context)
        {
        }

        public virtual void OnUnequipped(PlayerWeaponContext context)
        {
        }

        public virtual void OnTick(PlayerWeaponContext context, float deltaTime)
        {
        }

        public void PlayFireSound(PlayerWeaponContext context)
        {
            PlayRandomClip(context, fireClips);
        }

        public void PlayRechargeReadySound(PlayerWeaponContext context)
        {
            PlayClip(context, rechargeReadyClip);
        }

        protected static void PlayClip(PlayerWeaponContext context, AudioClip clip)
        {
            context?.PlayOneShot(clip);
        }

        protected static void PlayRandomClip(PlayerWeaponContext context, AudioClip[] clips)
        {
            if (context == null || clips == null || clips.Length == 0)
            {
                return;
            }

            AudioClip chosen = clips[Random.Range(0, clips.Length)];
            context.PlayOneShot(chosen);
        }
    }
}