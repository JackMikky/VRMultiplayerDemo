using UnityEngine;

namespace TeamDefence.PlayerWeapons
{
    public static class PlayerWeaponConstants
    {
        public const string MenuRoot = "TeamDefence/PlayerWeapons/";
        public const int DefaultRaycastBufferSize = 16;
        public const int DefaultExcludedLayerMask = (1 << 2) | (1 << 6); // Ignore Raycast (2) | Player (6)
    }

    public enum PlayerWeaponTriggerMode
    {
        SinglePress,
        HoldContinuous
    }

    public readonly struct PlayerWeaponUseResult
    {
        public readonly bool DidFire;
        public readonly bool DidHit;
        public readonly Vector3 Origin;
        public readonly Vector3 EndPoint;
        public readonly Collider HitCollider;

        private PlayerWeaponUseResult(bool didFire, bool didHit, Vector3 origin, Vector3 endPoint, Collider hitCollider)
        {
            DidFire = didFire;
            DidHit = didHit;
            Origin = origin;
            EndPoint = endPoint;
            HitCollider = hitCollider;
        }

        public static PlayerWeaponUseResult Blocked()
        {
            return new PlayerWeaponUseResult(false, false, Vector3.zero, Vector3.zero, null);
        }

        public static PlayerWeaponUseResult Fired(Vector3 origin, Vector3 endPoint, bool didHit, Collider hitCollider = null)
        {
            return new PlayerWeaponUseResult(true, didHit, origin, endPoint, hitCollider);
        }
    }
}

