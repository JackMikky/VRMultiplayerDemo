using UnityEngine;

namespace TeamDefence.PlayerWeapons
{
    /// <summary>
    /// Base ScriptableObject for hitscan / raycast player weapons.
    /// Automatically filters out the weapon's own colliders without per-frame GC allocations.
    /// </summary>
    public abstract class RaycastPlayerWeaponSO : PlayerWeaponDataBase
    {
        [Header("Raycast")]
        [Tooltip("Layers eligible to be hit. Defaults to everything except Ignore Raycast and Player.")]
        [SerializeField] private LayerMask hitMask = ~PlayerWeaponConstants.DefaultExcludedLayerMask;

        [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Ignore;

        public LayerMask HitMask => hitMask;

        protected override PlayerWeaponUseResult PerformUse(PlayerWeaponContext context)
        {
            Vector3 origin = context.FirePoint.position;
            Vector3 direction = context.FirePoint.forward;

            bool didHit = TryCastFilteredRay(context, origin, direction, MaxRange, out RaycastHit hit);
            Vector3 endPoint = didHit ? hit.point : origin + direction * MaxRange;

            if (didHit)
            {
                OnHitTarget(context, hit);
            }

            return PlayerWeaponUseResult.Fired(origin, endPoint, didHit, didHit ? hit.collider : null);
        }

        public override Vector3 ResolveAimEndPoint(PlayerWeaponContext context)
        {
            if (context == null || context.FirePoint == null)
            {
                return Vector3.zero;
            }

            Vector3 origin = context.FirePoint.position;
            Vector3 direction = context.FirePoint.forward;
            float aimDistance = Mathf.Min(AimLaserMaxDistance, MaxRange);

            if (TryCastFilteredRay(context, origin, direction, aimDistance, out RaycastHit hit))
            {
                return hit.point;
            }

            return origin + direction * aimDistance;
        }

        protected abstract void OnHitTarget(PlayerWeaponContext context, RaycastHit hit);

        protected bool TryCastFilteredRay(
            PlayerWeaponContext context,
            Vector3 origin,
            Vector3 direction,
            float distance,
            out RaycastHit closestHit)
        {
            closestHit = default;
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                direction,
                context.RaycastBuffer,
                distance,
                hitMask,
                triggerInteraction);

            float bestDistance = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit candidate = context.RaycastBuffer[i];
                if (candidate.collider == null || context.IsIgnoredCollider(candidate.collider))
                {
                    continue;
                }

                if (candidate.distance < bestDistance)
                {
                    bestDistance = candidate.distance;
                    closestHit = candidate;
                    found = true;
                }
            }

            return found;
        }
    }
}

