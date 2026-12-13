using System;
using System.Collections.Generic;
using UnityEngine;

namespace TeamDefence.PlayerWeapons
{
    /// <summary>
    /// Holds per-instance runtime references and mutable weapon state for a single PlayerWeaponController.
    /// </summary>
    public class PlayerWeaponContext
    {
        private readonly Func<float> timeProvider;
        private readonly Collider[] ignoredColliders;
        private AudioSource audioSource;

        public Transform FirePoint { get; set; }

        public AudioSource AudioSource
        {
            get => audioSource;
            set
            {
                audioSource = value;
                PitchRandomizer = value != null ? value.GetComponent<AudioPitchRandomizer>() : null;
            }
        }

        public AudioPitchRandomizer PitchRandomizer { get; private set; }
        public LineRenderer EffectLine { get; set; }
        public WeaponCooldownTracker Cooldown { get; } = new WeaponCooldownTracker();
        public RaycastHit[] RaycastBuffer { get; } = new RaycastHit[PlayerWeaponConstants.DefaultRaycastBufferSize];

        public ulong OwnerClientId { get; set; }
        public bool IsEquipped { get; set; }
        public bool IsTriggerHeld { get; set; }

        public float CurrentTime => timeProvider != null ? timeProvider() : Time.time;
        public IReadOnlyList<Collider> IgnoredColliders => ignoredColliders;

        public PlayerWeaponContext(
            Transform firePoint,
            Collider[] ignoredColliders = null,
            AudioSource audioSource = null,
            LineRenderer effectLine = null,
            Func<float> timeProvider = null)
        {
            FirePoint = firePoint;
            this.ignoredColliders = ignoredColliders ?? Array.Empty<Collider>();
            AudioSource = audioSource;
            EffectLine = effectLine;
            this.timeProvider = timeProvider;
        }

        public bool IsIgnoredCollider(Collider candidate)
        {
            if (candidate == null)
            {
                return false;
            }

            for (int i = 0; i < ignoredColliders.Length; i++)
            {
                if (ignoredColliders[i] == candidate)
                {
                    return true;
                }
            }

            return false;
        }

        public void PlayOneShot(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            if (PitchRandomizer != null)
            {
                PitchRandomizer.PlayOneShot(clip);
                return;
            }

            if (audioSource != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }
    }
}

