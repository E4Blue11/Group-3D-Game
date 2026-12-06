using UnityEngine;
using UnityEngine.Audio;

public class SandevistanAudio : MonoBehaviour
{
    [Header("References")]
    public Sandevistan sandevistan;
    public AudioMixer audioMixer;

    [Header("Audio Slowdown")]
    [Range(0.1f, 1f)]
    public float weaponsPitch = 0.5f;

    [Range(0.1f, 1f)]
    public float zombiesPitch = 0.3f;

    [Range(0.1f, 1f)]
    public float environmentPitch = 0.5f;

    private bool wasActive;

    void Start()
    {
        if (sandevistan == null)
            sandevistan = GetComponent<Sandevistan>();

        RestoreAudio();
    }

    void LateUpdate()
    {
        if (sandevistan == null || audioMixer == null)
            return;

        bool isActive =
            sandevistan.isActiveAndEnabled &&
            sandevistan.IsActive;

        // Change audio when Sandevistan activates or ends
        if (isActive != wasActive)
        {
            if (isActive)
                SlowAudio();
            else
                RestoreAudio();

            wasActive = isActive;
        }
    }

    void SlowAudio()
    {
        if (audioMixer == null)
            return;

        audioMixer.SetFloat("WeaponsPitch", weaponsPitch);
        audioMixer.SetFloat("ZombiesPitch", zombiesPitch);
        audioMixer.SetFloat("EnvironmentPitch", environmentPitch);
    }

    void RestoreAudio()
    {
        if (audioMixer == null)
            return;

        // Return sounds to normal pitch
        audioMixer.SetFloat("WeaponsPitch", 1f);
        audioMixer.SetFloat("ZombiesPitch", 1f);
        audioMixer.SetFloat("EnvironmentPitch", 1f);
    }

    void OnDisable()
    {
        RestoreAudio();
        wasActive = false;
    }
}
