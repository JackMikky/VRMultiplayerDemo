using UnityEngine;

/// <summary>
/// Randomizes AudioSource.pitch within [minPitch, maxPitch] before each clip playback
/// so repeated weapon, item, or UI sound effects feel natural rather than robotic.
/// </summary>
[RequireComponent(typeof(AudioSource))]
[DisallowMultipleComponent]
public class AudioPitchRandomizer : MonoBehaviour
{
    private const float MinAllowedPitch = 0.1f;
    private const float MaxAllowedPitch = 3.0f;

    [SerializeField, Range(MinAllowedPitch, MaxAllowedPitch)]
    private float minPitch = 0.94f;

    [SerializeField, Range(MinAllowedPitch, MaxAllowedPitch)]
    private float maxPitch = 1.06f;

    private AudioSource cachedSource;

    public float MinPitch => minPitch;
    public float MaxPitch => maxPitch;

    private AudioSource Source => cachedSource != null ? cachedSource : (cachedSource = GetComponent<AudioSource>());

    private void Awake()
    {
        cachedSource = GetComponent<AudioSource>();
    }

    private void OnValidate()
    {
        if (maxPitch < minPitch)
        {
            maxPitch = minPitch;
        }
    }

    public void ConfigurePitchRange(float min, float max)
    {
        float clampedMin = Mathf.Clamp(Mathf.Min(min, max), MinAllowedPitch, MaxAllowedPitch);
        float clampedMax = Mathf.Clamp(Mathf.Max(min, max), MinAllowedPitch, MaxAllowedPitch);
        minPitch = clampedMin;
        maxPitch = clampedMax;
    }

    public float ApplyRandomPitch()
    {
        AudioSource source = Source;
        if (source == null)
        {
            return 1f;
        }

        float low = Mathf.Min(minPitch, maxPitch);
        float high = Mathf.Max(minPitch, maxPitch);
        float chosenPitch = Random.Range(low, high);
        source.pitch = chosenPitch;
        return chosenPitch;
    }

    public void Play()
    {
        AudioSource source = Source;
        if (source == null)
        {
            return;
        }

        ApplyRandomPitch();
        source.Play();
    }

    public void PlayOneShot(AudioClip clip)
    {
        PlayOneShot(clip, 1f);
    }

    public void PlayOneShot(AudioClip clip, float volumeScale)
    {
        AudioSource source = Source;
        if (source == null || clip == null)
        {
            return;
        }

        ApplyRandomPitch();
        source.PlayOneShot(clip, volumeScale);
    }
}

