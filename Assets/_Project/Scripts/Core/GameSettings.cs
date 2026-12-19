using System;
using UnityEngine;

/// <summary>
/// Persisted user settings for mouse look sensitivity and master audio volume.
/// </summary>
public static class GameSettings
{
    private const string SensitivityPrefsKey = "ZombieHunter.MouseSensitivity";
    private const string VolumePrefsKey = "ZombieHunter.MasterVolume";

    public const float DefaultSensitivity = 0.16f;
    public const float MinSensitivity = 0.04f;
    public const float MaxSensitivity = 0.50f;
    public const float DefaultVolume = 0.85f;

    private static bool loaded;
    private static float mouseSensitivity = DefaultSensitivity;
    private static float masterVolume = DefaultVolume;

    public static float MouseSensitivity
    {
        get { EnsureLoaded(); return mouseSensitivity; }
        set
        {
            EnsureLoaded();
            mouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(SensitivityPrefsKey, mouseSensitivity);
            Changed?.Invoke();
        }
    }

    public static float MasterVolume
    {
        get { EnsureLoaded(); return masterVolume; }
        set
        {
            EnsureLoaded();
            masterVolume = Mathf.Clamp01(value);
            AudioListener.volume = masterVolume;
            PlayerPrefs.SetFloat(VolumePrefsKey, masterVolume);
            Changed?.Invoke();
        }
    }

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        loaded = false;
        Changed = null;
    }

    public static void EnsureLoaded()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityPrefsKey, DefaultSensitivity), MinSensitivity, MaxSensitivity);
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefsKey, DefaultVolume));
        AudioListener.volume = masterVolume;
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }
}
