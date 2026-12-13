using UnityEngine;

namespace TeamDefence.PlayerWeapons
{
    /// <summary>
    /// Per-weapon runtime recharge tracker. Keeps mutable timing state out of shared ScriptableObjects.
    /// </summary>
    public class WeaponCooldownTracker
    {
        private float nextReadyTime;
        private float activeCooldownDuration;
        private bool waitingForRechargeNotification;

        public bool IsReady(float currentTime)
        {
            return currentTime >= nextReadyTime;
        }

        public float GetChargeProgress(float currentTime)
        {
            if (IsReady(currentTime) || activeCooldownDuration <= 0f)
            {
                return 1f;
            }

            float remaining = nextReadyTime - currentTime;
            return 1f - Mathf.Clamp01(remaining / activeCooldownDuration);
        }

        public bool TryConsume(float currentTime, float cooldownSeconds)
        {
            if (!IsReady(currentTime))
            {
                return false;
            }

            if (cooldownSeconds > 0f)
            {
                activeCooldownDuration = cooldownSeconds;
                nextReadyTime = currentTime + cooldownSeconds;
                waitingForRechargeNotification = true;
            }
            else
            {
                activeCooldownDuration = 0f;
                nextReadyTime = currentTime;
                waitingForRechargeNotification = false;
            }

            return true;
        }

        /// <summary>
        /// Returns true once when a recharge cycle transitions from charging back to ready.
        /// </summary>
        public bool PollBecameReady(float currentTime)
        {
            if (!waitingForRechargeNotification || !IsReady(currentTime))
            {
                return false;
            }

            waitingForRechargeNotification = false;
            return true;
        }

        public void Reset()
        {
            nextReadyTime = 0f;
            activeCooldownDuration = 0f;
            waitingForRechargeNotification = false;
        }
    }
}

