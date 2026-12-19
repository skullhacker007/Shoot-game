using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Self-contained procedural 3D sound effects for firearms, bullet impacts,
/// sword/axe/unarmed swings, zombie vocals (formant-based), and water splashes.
/// Pre-synthesizes AudioClips once and plays them through a pooled ring buffer of AudioSources.
/// Firearms share one recorded gunshot; all zombie sounds share one recorded zombie clip.
/// </summary>
public class GameAudio : MonoBehaviour
{
    private const int SampleRate = 22050;
    private const int PoolSize = 18;
    private const float TwoPi = Mathf.PI * 2f;

    private static GameAudio instance;
    private static readonly Dictionary<string, AudioClip> ClipCache = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, AudioClip[]> RecordedVariants = new Dictionary<string, AudioClip[]>();
    private static AudioClip[] allRecordedClips;

    public static readonly string[] AllClipKeys =
    {
        "gun_pistol",
        "gun_smg",
        "gun_rifle",
        "gun_shotgun",
        "hit_flesh",
        "hit_metal",
        "swing_light",
        "swing_heavy",
        "swing_punch",
        "melee_hit",
        "melee_hit_heavy",
        "weapon_swap",
        "reload_gun",
        "hitmarker",
        "hitmarker_kill",
        "headshot_ping",
        "zombie_groan_a",
        "zombie_groan_b",
        "zombie_attack",
        "zombie_hit",
        "zombie_death",
        "water_splash",
        "water_stroke",
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
        foreach (KeyValuePair<string, AudioClip> kvp in ClipCache)
        {
            if (kvp.Value != null)
            {
                Destroy(kvp.Value);
            }
        }
        ClipCache.Clear();
        RecordedVariants.Clear();
        allRecordedClips = null;
    }

    public static void PreloadAllClips()
    {
        EnsureInstance();
        for (int i = 0; i < AllClipKeys.Length; i++)
        {
            AudioClip clip = GetOrCreateClip(AllClipKeys[i]);
            EnsureAudioDataLoaded(clip);
        }
    }

    public static System.Collections.IEnumerator PreloadAllClipsRoutine(int clipsPerFrame = 2)
    {
        EnsureInstance();
        int perFrame = Mathf.Max(1, clipsPerFrame);
        for (int i = 0; i < AllClipKeys.Length; i++)
        {
            AudioClip clip = GetOrCreateClip(AllClipKeys[i]);
            EnsureAudioDataLoaded(clip);
            if ((i + 1) % perFrame == 0)
            {
                yield return null;
            }
        }
    }

    private static void EnsureAudioDataLoaded(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private readonly AudioSource[] sources = new AudioSource[PoolSize];
    private readonly float[] sourcePlayStart = new float[PoolSize];
    private readonly int[] sourcePriorities = new int[PoolSize];
    private int nextSourceIndex;

    public static void PlayGunshot(string weaponName, Vector3 position)
    {
        EnsureInstance();
        string key = weaponName switch
        {
            "M1911" => "gun_pistol",
            "Uzi" => "gun_smg",
            "Bennelli_M4" => "gun_shotgun",
            _ => "gun_rifle",
        };
        float pitch = Random.Range(0.96f, 1.04f);
        float vol = weaponName == "Bennelli_M4" ? 0.95f : (weaponName == "Uzi" ? 0.7f : 0.85f);
        float maxDistance = weaponName == "Bennelli_M4" ? 125f : (weaponName == "Uzi" ? 95f : (weaponName == "M1911" ? 85f : 180f));
        instance.PlayClipAt(GetOrCreateClip(key), position, vol, pitch, 2f, maxDistance, priority: 10);
    }

    public static void PlayEmptyClick(Vector3 position)
    {
        // Trigger-pull click disabled: pulling the trigger on an empty magazine plays no sound.
    }

    public static void PlayReload(Vector3 position)
    {
        EnsureInstance();
        instance.PlayClipAt(GetOrCreateClip("reload_gun"), position, 0.55f, Random.Range(0.96f, 1.04f), 0.5f, 14f, priority: 8);
    }

    public static void PlayHitmarker(bool kill, bool headshot)
    {
        EnsureInstance();
        string key = headshot ? "headshot_ping" : (kill ? "hitmarker_kill" : "hitmarker");
        float vol = headshot ? 0.52f : (kill ? 0.45f : 0.28f);
        instance.Play2DClip(GetOrCreateClip(key), vol, Random.Range(0.97f, 1.03f));
    }

    public static void PlayBulletImpact(Vector3 position, bool hitEnemy)
    {
        EnsureInstance();
        string key = hitEnemy ? "hit_flesh" : "hit_metal";
        instance.PlayClipAt(GetOrCreateClip(key), position, hitEnemy ? 0.62f : 0.35f, Random.Range(0.9f, 1.15f), 1f, 32f);
    }

    public static void PlaySwordSwing(bool heavy, bool isUnarmed, Vector3 position)
    {
        EnsureInstance();
        string key = isUnarmed ? "swing_punch" : (heavy ? "swing_heavy" : "swing_light");
        float vol = isUnarmed ? 0.45f : (heavy ? 0.72f : 0.60f);
        instance.PlayClipAt(GetOrCreateClip(key), position, vol, Random.Range(0.92f, 1.08f), 1f, 22f);
    }

    public static void PlayMeleeHit(bool heavy, Vector3 position)
    {
        EnsureInstance();
        string key = heavy ? "melee_hit_heavy" : "melee_hit";
        instance.PlayClipAt(GetOrCreateClip(key), position, heavy ? 0.85f : 0.70f, Random.Range(0.92f, 1.06f), 1f, 28f);
    }

    public static void PlayWeaponSwap(Vector3 position)
    {
        EnsureInstance();
        instance.PlayClipAt(GetOrCreateClip("weapon_swap"), position, 0.45f, Random.Range(0.96f, 1.04f), 0.5f, 15f);
    }

    public static void PlayZombieGroan(Vector3 position, float pitchScale = 1f)
    {
        EnsureInstance();
        string key = Random.value < 0.5f ? "zombie_groan_a" : "zombie_groan_b";
        instance.PlayClipAt(GetOrCreateClip(key), position, 0.6f, pitchScale * Random.Range(0.88f, 1.10f), 2f, 48f);
    }

    public static void PlayZombieAttack(Vector3 position, float pitchScale = 1f)
    {
        EnsureInstance();
        instance.PlayClipAt(GetOrCreateClip("zombie_attack"), position, 0.75f, pitchScale * Random.Range(0.90f, 1.08f), 1.5f, 52f);
    }

    public static void PlayZombieHit(Vector3 position)
    {
        EnsureInstance();
        instance.PlayClipAt(GetOrCreateClip("zombie_hit"), position, 0.58f, Random.Range(0.88f, 1.12f), 1.5f, 42f);
    }

    public static void PlayZombieDeath(Vector3 position)
    {
        EnsureInstance();
        instance.PlayClipAt(GetOrCreateClip("zombie_death"), position, 0.72f, Random.Range(0.90f, 1.05f), 1.5f, 58f);
    }

    public static void PlayWaterSplash(Vector3 position, bool bigSplash)
    {
        EnsureInstance();
        string key = bigSplash ? "water_splash" : "water_stroke";
        instance.PlayClipAt(GetOrCreateClip(key), position, bigSplash ? 0.65f : 0.36f, Random.Range(0.92f, 1.08f), 1f, 26f);
    }

    private static void EnsureInstance()
    {
        if (instance != null)
        {
            return;
        }

        GameObject host = new GameObject("GameAudio");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<GameAudio>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        for (int i = 0; i < PoolSize; i++)
        {
            GameObject child = new GameObject("AudioSrc_" + i);
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.dopplerLevel = 0f;
            src.spread = 25f;
            src.priority = 64;
            src.reverbZoneMix = 0.85f;
            src.panStereo = 0f;
            sources[i] = src;
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Play2DClip(AudioClip clip, float volume, float pitch)
    {
        if (clip == null) return;
        int idx = SelectAudioSourceIndex(12);
        AudioSource src = sources[idx];
        if (src == null) return;

        src.spatialBlend = 0f;
        src.clip = clip;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
        sourcePlayStart[idx] = Time.unscaledTime;
        sourcePriorities[idx] = 12;
        src.Play();
    }

    private void PlayClipAt(AudioClip clip, Vector3 position, float volume, float pitch, float minDist, float maxDist, int priority = 5)
    {
        if (clip == null)
        {
            return;
        }

        int idx = SelectAudioSourceIndex(priority);
        AudioSource src = sources[idx];
        if (src == null)
        {
            return;
        }

        src.spatialBlend = 1f;
        src.transform.position = position;
        src.clip = clip;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
        src.minDistance = Mathf.Max(0.1f, minDist);
        src.maxDistance = Mathf.Max(src.minDistance + 1f, maxDist);
        sourcePlayStart[idx] = Time.unscaledTime;
        sourcePriorities[idx] = priority;
        src.Play();
    }

    private int SelectAudioSourceIndex(int incomingPriority)
    {
        // Prefer an idle AudioSource first so loud active sounds (e.g. gunshots) are never cut off.
        for (int i = 0; i < PoolSize; i++)
        {
            int idx = (nextSourceIndex + i) % PoolSize;
            if (sources[idx] != null && !sources[idx].isPlaying)
            {
                nextSourceIndex = (idx + 1) % PoolSize;
                return idx;
            }
        }

        // All sources busy: steal the oldest source with priority <= incomingPriority.
        int bestIdx = -1;
        float oldestTime = float.MaxValue;
        int lowestPriority = incomingPriority + 1;
        for (int i = 0; i < PoolSize; i++)
        {
            if (sourcePriorities[i] > incomingPriority)
            {
                continue;
            }
            if (sourcePriorities[i] < lowestPriority || (sourcePriorities[i] == lowestPriority && sourcePlayStart[i] < oldestTime))
            {
                lowestPriority = sourcePriorities[i];
                oldestTime = sourcePlayStart[i];
                bestIdx = i;
            }
        }

        if (bestIdx < 0)
        {
            // Every active source has higher priority; reuse the oldest lowest-priority slot.
            bestIdx = nextSourceIndex;
            lowestPriority = int.MaxValue;
            oldestTime = float.MaxValue;
            for (int i = 0; i < PoolSize; i++)
            {
                if (sourcePriorities[i] < lowestPriority || (sourcePriorities[i] == lowestPriority && sourcePlayStart[i] < oldestTime))
                {
                    lowestPriority = sourcePriorities[i];
                    oldestTime = sourcePlayStart[i];
                    bestIdx = i;
                }
            }
        }

        nextSourceIndex = (bestIdx + 1) % PoolSize;
        return bestIdx;
    }

    private static AudioClip GetOrCreateClip(string key)
    {
        // Shared recorded sounds:
        // Every firearm uses Resources/Audio/gunshot.mp3.
        // Every zombie vocal/action uses Resources/Audio/zombie.mp3.
        // If either file is missing, continue to the original recorded-variant
        // lookup and procedural fallback below.
        string sharedResourceName = null;

        if (key.StartsWith("gun_", System.StringComparison.OrdinalIgnoreCase))
        {
            sharedResourceName = "gunshot";
        }
        else if (key.StartsWith("zombie_", System.StringComparison.OrdinalIgnoreCase))
        {
            sharedResourceName = "zombie";
        }

        if (!string.IsNullOrEmpty(sharedResourceName))
        {
            if (ClipCache.TryGetValue(key, out AudioClip sharedCached) && sharedCached != null)
            {
                return sharedCached;
            }

            AudioClip sharedRecorded = Resources.Load<AudioClip>("Audio/" + sharedResourceName);
            if (sharedRecorded != null)
            {
                EnsureAudioDataLoaded(sharedRecorded);
                ClipCache[key] = sharedRecorded;
                return sharedRecorded;
            }
        }

        // Other recorded effects can still use exact names or numbered variants.
        AudioClip[] variants = GetRecordedVariants(key);
        if (variants.Length > 0)
        {
            return variants[Random.Range(0, variants.Length)];
        }

        // Cache synthesized fallback clips so they are only generated once.
        if (ClipCache.TryGetValue(key, out AudioClip cached) && cached != null)
        {
            return cached;
        }

        AudioClip created = key switch
        {
            "gun_pistol" => BuildGunshotClip(key, GunProfile.Pistol),
            "gun_smg" => BuildGunshotClip(key, GunProfile.Smg),
            "gun_rifle" => BuildGunshotClip(key, GunProfile.Rifle),
            "gun_shotgun" => BuildGunshotClip(key, GunProfile.Shotgun),
            "hit_flesh" => BuildImpactClip(key, 0.12f, 120f, 22f, false),
            "hit_metal" => BuildImpactClip(key, 0.16f, 920f, 18f, true),
            "swing_light" => BuildWhooshClip(key, 0.22f, 480f, 160f),
            "swing_heavy" => BuildWhooshClip(key, 0.34f, 340f, 105f),
            "swing_punch" => BuildWhooshClip(key, 0.16f, 380f, 140f),
            "melee_hit" => BuildSlashHitClip(key, 0.18f, 520f),
            "melee_hit_heavy" => BuildSlashHitClip(key, 0.25f, 390f),
            "weapon_swap" => BuildWhooshClip(key, 0.13f, 650f, 290f),
            "empty_click" => BuildImpactClip(key, 0.055f, 1650f, 65f, true),
            "reload_gun" => BuildWhooshClip(key, 0.24f, 920f, 410f),
            "hitmarker" => BuildImpactClip(key, 0.05f, 1480f, 70f, true),
            "hitmarker_kill" => BuildImpactClip(key, 0.09f, 980f, 38f, true),
            "headshot_ping" => BuildImpactClip(key, 0.11f, 2150f, 32f, true),
            "zombie_groan_a" => BuildVoiceClip(key, VoiceProfile.GroanLow),
            "zombie_groan_b" => BuildVoiceClip(key, VoiceProfile.GroanHigh),
            "zombie_attack" => BuildVoiceClip(key, VoiceProfile.Snarl),
            "zombie_hit" => BuildVoiceClip(key, VoiceProfile.Grunt),
            "zombie_death" => BuildVoiceClip(key, VoiceProfile.Death),
            "water_splash" => BuildWaterClip(key, 0.45f, true),
            "water_stroke" => BuildSwimStrokeClip(key, 1.4f),
            _ => null,
        };

        if (created != null)
        {
            ClipCache[key] = created;
        }

        return created;
    }

    private static AudioClip[] GetRecordedVariants(string key)
    {
        if (RecordedVariants.TryGetValue(key, out AudioClip[] cached))
        {
            return cached;
        }

        if (allRecordedClips == null)
        {
            allRecordedClips = Resources.LoadAll<AudioClip>("Audio");
            for (int i = 0; i < allRecordedClips.Length; i++)
            {
                EnsureAudioDataLoaded(allRecordedClips[i]);
            }
        }

        List<AudioClip> matches = new List<AudioClip>();

        for (int i = 0; i < allRecordedClips.Length; i++)
        {
            AudioClip clip = allRecordedClips[i];
            if (clip == null)
            {
                continue;
            }

            // Match the exact base name or numbered variants such as zombie_attack_03.
            if (clip.name == key || clip.name.StartsWith(key + "_", System.StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(clip);
            }
        }

        AudioClip[] result = matches.ToArray();
        RecordedVariants[key] = result;
        return result;
    }

    // ---------------------------------------------------------------------
    // Gunshots
    // ---------------------------------------------------------------------

    /// <summary>Per-weapon shaping values for the layered gunshot synthesizer.</summary>
    private sealed class GunProfile
    {
        public float Duration;      // audible length before the echo tail
        public float CrackFreq;     // high-pass cutoff of the supersonic crack
        public float CrackDecay;    // exponential decay of the crack
        public float BodyFreq;      // start frequency of the low body thump
        public float BodyDecay;     // exponential decay of the thump
        public float BodyGain;      // thump level
        public float BlastCutoff;   // low-pass cutoff of the muzzle blast noise
        public float BlastDecay;    // exponential decay of the blast
        public float Gain;          // overall gain before normalization
        public float EchoSeconds;   // slap-back delay
        public float EchoFeedback;  // slap-back amount

        public static readonly GunProfile Pistol = new GunProfile
        {
            Duration = 0.9f, CrackFreq = 1800f, CrackDecay = 520f, BodyFreq = 150f, BodyDecay = 60f,
            BodyGain = 0.55f, BlastCutoff = 700f, BlastDecay = 16f, Gain = 1f, EchoSeconds = 0.11f, EchoFeedback = 0.32f,
        };

        public static readonly GunProfile Rifle = new GunProfile
        {
            Duration = 1.2f, CrackFreq = 1400f, CrackDecay = 420f, BodyFreq = 115f, BodyDecay = 40f,
            BodyGain = 0.75f, BlastCutoff = 520f, BlastDecay = 9f, Gain = 1f, EchoSeconds = 0.17f, EchoFeedback = 0.36f,
        };

        public static readonly GunProfile Smg = new GunProfile
        {
            Duration = 0.8f, CrackFreq = 2000f, CrackDecay = 600f, BodyFreq = 170f, BodyDecay = 55f,
            BodyGain = 0.5f, BlastCutoff = 900f, BlastDecay = 18f, Gain = 0.9f, EchoSeconds = 0.09f, EchoFeedback = 0.28f,
        };

        public static readonly GunProfile Shotgun = new GunProfile
        {
            Duration = 1.5f, CrackFreq = 1100f, CrackDecay = 300f, BodyFreq = 95f, BodyDecay = 28f,
            BodyGain = 1f, BlastCutoff = 420f, BlastDecay = 6f, Gain = 1.1f, EchoSeconds = 0.22f, EchoFeedback = 0.4f,
        };
    }

    private static AudioClip BuildGunshotClip(string name, GunProfile p)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * p.Duration));
        float[] dry = new float[count];
        System.Random rng = new System.Random(name.GetHashCode());

        Biquad crackHp = new Biquad();
        crackHp.SetHighPass(p.CrackFreq, 0.7f);
        Biquad clickBp = new Biquad();
        clickBp.SetBandPass(3400f, 2.5f);
        Biquad blastLp = new Biquad();
        blastLp.SetLowPass(p.BlastCutoff, 0.7f);
        float bodyPhase = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)SampleRate;
            float white = RandSigned(rng);

            // Supersonic crack: very short, bright noise burst.
            float crack = crackHp.Run(white) * Mathf.Exp(-t * p.CrackDecay) * 0.95f;

            // Mechanical click (action / hammer) about 4 ms after the crack.
            float click = 0f;
            if (t > 0.004f && t < 0.014f)
            {
                click = clickBp.Run(white) * Mathf.Exp(-(t - 0.004f) * 900f) * 0.7f;
            }

            // Body thump: pitch sweeps down from about 1.6x to 0.5x the base frequency.
            float freq = p.BodyFreq * Mathf.Lerp(1.6f, 0.5f, Mathf.Clamp01(t * 12f));
            bodyPhase += TwoPi * freq / SampleRate;
            float body = (Mathf.Sin(bodyPhase) + 0.35f * Mathf.Sin(bodyPhase * 2f)) * Mathf.Exp(-t * p.BodyDecay) * p.BodyGain;

            // Low-passed muzzle blast with a 2 ms rise.
            float rise = Mathf.Clamp01(t / 0.002f);
            float blast = blastLp.Run(white) * rise * Mathf.Exp(-t * p.BlastDecay) * 1.6f;

            dry[i] = (crack + click + body + blast) * p.Gain;
        }

        // Slap-back echo: two feedback taps give the outdoor reflection character.
        float[] wet = new float[count];
        int d1 = Mathf.Max(1, Mathf.RoundToInt(p.EchoSeconds * SampleRate));
        int d2 = Mathf.Max(1, Mathf.RoundToInt(p.EchoSeconds * 1.63f * SampleRate));
        for (int i = 0; i < count; i++)
        {
            float v = dry[i];
            if (i >= d1) v += wet[i - d1] * p.EchoFeedback;
            if (i >= d2) v += wet[i - d2] * p.EchoFeedback * 0.6f;
            wet[i] = v;
        }

        ApplyFadeOut(wet, 0.03f);
        Normalize(wet, 0.92f);
        return CreateClip(name, wet);
    }

    // ---------------------------------------------------------------------
    // Zombie vocals (glottal-style source + three resonant formants)
    // ---------------------------------------------------------------------

    /// <summary>Describes one zombie vocalization: pitch contour, vowel formants, breath and rasp.</summary>
    private sealed class VoiceProfile
    {
        public float Duration;
        public float F0Start, F0End;        // fundamental pitch contour (Hz)
        public float F1Start, F1End;        // first formant (vowel openness)
        public float F2Start, F2End;        // second formant (vowel front/back)
        public float F3;                    // third formant (throat color)
        public float Vibrato;               // relative pitch wobble depth
        public float Jitter;                // relative random pitch noise
        public float Breath;                // breathy noise level
        public float Rasp;                  // distortion of the source
        public float Attack, Release;       // envelope times (seconds)

        public static readonly VoiceProfile GroanLow = new VoiceProfile
        {
            Duration = 1.1f, F0Start = 105f, F0End = 78f, F1Start = 520f, F1End = 340f, F2Start = 1050f, F2End = 760f,
            F3 = 2500f, Vibrato = 0.03f, Jitter = 0.02f, Breath = 0.12f, Rasp = 0.35f, Attack = 0.25f, Release = 0.4f,
        };

        public static readonly VoiceProfile GroanHigh = new VoiceProfile
        {
            Duration = 0.95f, F0Start = 135f, F0End = 92f, F1Start = 600f, F1End = 380f, F2Start = 1250f, F2End = 900f,
            F3 = 2600f, Vibrato = 0.04f, Jitter = 0.025f, Breath = 0.18f, Rasp = 0.25f, Attack = 0.2f, Release = 0.35f,
        };

        public static readonly VoiceProfile Snarl = new VoiceProfile
        {
            Duration = 0.55f, F0Start = 170f, F0End = 110f, F1Start = 760f, F1End = 420f, F2Start = 1500f, F2End = 1100f,
            F3 = 2800f, Vibrato = 0.02f, Jitter = 0.04f, Breath = 0.3f, Rasp = 0.6f, Attack = 0.04f, Release = 0.25f,
        };

        public static readonly VoiceProfile Grunt = new VoiceProfile
        {
            Duration = 0.3f, F0Start = 190f, F0End = 150f, F1Start = 700f, F1End = 600f, F2Start = 1400f, F2End = 1300f,
            F3 = 2700f, Vibrato = 0.02f, Jitter = 0.03f, Breath = 0.25f, Rasp = 0.4f, Attack = 0.02f, Release = 0.18f,
        };

        public static readonly VoiceProfile Death = new VoiceProfile
        {
            Duration = 1.4f, F0Start = 150f, F0End = 45f, F1Start = 500f, F1End = 300f, F2Start = 900f, F2End = 500f,
            F3 = 2200f, Vibrato = 0.05f, Jitter = 0.04f, Breath = 0.35f, Rasp = 0.5f, Attack = 0.05f, Release = 0.7f,
        };
    }

    private static AudioClip BuildVoiceClip(string name, VoiceProfile v)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * v.Duration));
        float[] data = new float[count];
        System.Random rng = new System.Random(name.GetHashCode());

        Biquad f1 = new Biquad();
        Biquad f2 = new Biquad();
        Biquad f3 = new Biquad();
        f3.SetBandPass(v.F3, 10f);
        Biquad breathHp = new Biquad();
        breathHp.SetHighPass(1200f, 0.7f);

        float phase = 0f;
        float vibPhase = 0f;

        for (int i = 0; i < count; i++)
        {
            float norm = i / (float)count;
            float t = i / (float)SampleRate;

            // Pitch: contour + vibrato + small random jitter.
            float f0 = Mathf.Lerp(v.F0Start, v.F0End, norm);
            vibPhase += TwoPi * 5.2f / SampleRate;
            float vib = 1f + Mathf.Sin(vibPhase) * v.Vibrato;
            float jitter = 1f + RandSigned(rng) * v.Jitter;
            phase += f0 * vib * jitter / SampleRate;
            if (phase >= 1f) phase -= 1f;

            // Glottal-style source: sawtooth with extra harmonic distortion for rasp.
            float saw = 2f * phase - 1f;
            float source = saw + v.Rasp * Mathf.Sin(TwoPi * phase * 3f) * 0.5f;
            source = Mathf.Clamp(source * (1f + v.Rasp), -1f, 1f);

            // Three resonant formants shape the vowel; the first two glide over time.
            f1.SetBandPass(Mathf.Lerp(v.F1Start, v.F1End, norm), 6f);
            f2.SetBandPass(Mathf.Lerp(v.F2Start, v.F2End, norm), 8f);
            float voiced = f1.Run(source) * 1.0f + f2.Run(source) * 0.6f + f3.Run(source) * 0.35f;

            // Breath noise, high-passed so it sounds like air rather than hiss.
            float breath = breathHp.Run(RandSigned(rng)) * v.Breath;

            float env = Envelope(t, v.Duration, v.Attack, v.Release);
            data[i] = (voiced + breath) * env;
        }

        Normalize(data, 0.8f);
        return CreateClip(name, data);
    }

    private static float Envelope(float t, float duration, float attack, float release)
    {
        float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / attack));
        float r = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((duration - t) / release));
        return a * r;
    }

    // ---------------------------------------------------------------------
    // Other effects (unchanged shapes)
    // ---------------------------------------------------------------------

    private static AudioClip BuildImpactClip(string name, float duration, float toneFreq, float decay, bool metallic)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[count];
        System.Random rng = new System.Random(name.GetHashCode());

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Exp(-t * decay);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float ring = metallic
                ? (Mathf.Sin(2f * Mathf.PI * toneFreq * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * (toneFreq * 1.73f) * t)) * 0.45f
                : Mathf.Sin(2f * Mathf.PI * (toneFreq * Mathf.Exp(-t * 8f)) * t) * 0.55f;
            data[i] = Mathf.Clamp((ring + white * 0.45f) * env, -0.9f, 0.9f);
        }

        return CreateClip(name, data);
    }

    private static AudioClip BuildWhooshClip(string name, float duration, float startCutoff, float endCutoff)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[count];
        System.Random rng = new System.Random(name.GetHashCode());
        float lp1 = 0f;
        float lp2 = 0f;

        for (int i = 0; i < count; i++)
        {
            float norm = (float)i / count;
            float t = (float)i / SampleRate;
            float env = Mathf.Sin(norm * Mathf.PI);
            env *= env;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cutoff = Mathf.Lerp(startCutoff, endCutoff, norm);
            float alpha = Mathf.Clamp01(2f * Mathf.PI * cutoff / SampleRate);

            lp1 = Mathf.Lerp(lp1, white, alpha);
            lp2 = Mathf.Lerp(lp2, lp1, alpha * 0.7f);
            float bp = lp1 - lp2 * 0.6f;

            // Slight blade whistle harmonic in peak of swing
            float bladeTone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(520f, 240f, norm) * t) * 0.08f;
            data[i] = Mathf.Clamp((bp * 1.9f + bladeTone) * env, -0.9f, 0.9f);
        }

        return CreateClip(name, data);
    }

    private static AudioClip BuildSlashHitClip(string name, float duration, float ringFreq)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[count];
        System.Random rng = new System.Random(name.GetHashCode());
        float lp = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Exp(-t * 17f);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, white, 0.35f);

            float thud = Mathf.Sin(2f * Mathf.PI * 105f * Mathf.Exp(-t * 6f) * t) * 0.65f;
            float edge = Mathf.Sin(2f * Mathf.PI * ringFreq * t) * Mathf.Exp(-t * 28f) * 0.35f;
            data[i] = Mathf.Clamp((thud + edge + lp * 0.55f) * env, -0.95f, 0.95f);
        }

        return CreateClip(name, data);
    }

    /// <summary>
    /// Gentle floating water while swimming: a soft, slowly bobbing low wash with no strokes or bubbles.
    /// Clips overlap when retriggered, so it reads as one continuous floating sound.
    /// </summary>
    private static AudioClip BuildSwimStrokeClip(string name, float duration)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[count];
        System.Random rng = new System.Random(name.GetHashCode());

        Biquad lowCut = new Biquad();
        lowCut.SetHighPass(120f, 0.7f);
        Biquad lowPass = new Biquad();
        lowPass.SetLowPass(900f, 0.7f);

        float brown = 0f;

        for (int i = 0; i < count; i++)
        {
            float norm = i / (float)count;
            float t = i / (float)SampleRate;
            float white = RandSigned(rng);

            // Brown-ish noise gives the deep, soft rumble of water under the body.
            brown = Mathf.Clamp(brown * 0.995f + white * 0.05f, -1f, 1f);
            float water = lowPass.Run(lowCut.Run(brown));

            // Slow bob, rising and falling about every 0.7 seconds.
            float bob = 0.75f + 0.25f * Mathf.Sin(TwoPi * t / 0.7f);

            // Soft edges so retriggered copies blend without clicks.
            float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(norm / 0.3f))
                      * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - norm) / 0.3f));

            data[i] = Mathf.Clamp(water * bob * env, -0.9f, 0.9f);
        }

        Normalize(data, 0.5f);
        return CreateClip(name, data);
    }

    private static AudioClip BuildWaterClip(string name, float duration, bool big)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[count];
        System.Random rng = new System.Random(name.GetHashCode());
        float lp = 0f;
        float bp = 0f;

        for (int i = 0; i < count; i++)
        {
            float norm = (float)i / count;
            float t = (float)i / SampleRate;
            float env = Mathf.Sin(Mathf.Clamp01(norm * 3.5f) * Mathf.PI * 0.5f) * Mathf.Exp(-norm * (big ? 3.2f : 4.2f));
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            float alpha = big ? 0.34f : 0.22f;
            lp = Mathf.Lerp(lp, white, alpha);
            bp = Mathf.Lerp(bp, white - lp, 0.45f);

            float bubble = Mathf.Sin(2f * Mathf.PI * (240f + 160f * Mathf.Sin(t * 28f)) * t) * 0.12f;
            data[i] = Mathf.Clamp((lp * 0.8f + bp * 0.55f + bubble) * env, -0.9f, 0.9f);
        }

        return CreateClip(name, data);
    }

    // ---------------------------------------------------------------------
    // DSP helpers
    // ---------------------------------------------------------------------

    /// <summary>Second-order IIR filter (RBJ cookbook coefficients), recomputed per call for sweeps.</summary>
    private sealed class Biquad
    {
        private float b0, b1, b2, a1, a2;
        private float x1, x2, y1, y2;

        public void SetLowPass(float freq, float q)
        {
            float w = TwoPi * Mathf.Min(freq, 10000f) / SampleRate;
            float cos = Mathf.Cos(w);
            float alpha = Mathf.Sin(w) / (2f * q);
            float a0 = 1f + alpha;
            b0 = (1f - cos) * 0.5f / a0;
            b1 = (1f - cos) / a0;
            b2 = b0;
            a1 = -2f * cos / a0;
            a2 = (1f - alpha) / a0;
        }

        public void SetHighPass(float freq, float q)
        {
            float w = TwoPi * Mathf.Min(freq, 10000f) / SampleRate;
            float cos = Mathf.Cos(w);
            float alpha = Mathf.Sin(w) / (2f * q);
            float a0 = 1f + alpha;
            b0 = (1f + cos) * 0.5f / a0;
            b1 = -(1f + cos) / a0;
            b2 = b0;
            a1 = -2f * cos / a0;
            a2 = (1f - alpha) / a0;
        }

        public void SetBandPass(float freq, float q)
        {
            float w = TwoPi * Mathf.Min(freq, 10000f) / SampleRate;
            float cos = Mathf.Cos(w);
            float alpha = Mathf.Sin(w) / (2f * q);
            float a0 = 1f + alpha;
            b0 = alpha / a0;
            b1 = 0f;
            b2 = -alpha / a0;
            a1 = -2f * cos / a0;
            a2 = (1f - alpha) / a0;
        }

        public float Run(float x)
        {
            float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1;
            x1 = x;
            y2 = y1;
            y1 = y;
            return y;
        }
    }

    private static float RandSigned(System.Random rng)
    {
        return (float)(rng.NextDouble() * 2.0 - 1.0);
    }

    private static void Normalize(float[] data, float peak)
    {
        float max = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            max = Mathf.Max(max, Mathf.Abs(data[i]));
        }

        if (max < 1e-5f)
        {
            return;
        }

        float scale = peak / max;
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = Mathf.Clamp(data[i] * scale, -1f, 1f);
        }
    }

    private static void ApplyFadeOut(float[] data, float seconds)
    {
        int fade = Mathf.Min(data.Length, Mathf.RoundToInt(seconds * SampleRate));
        int start = data.Length - fade;
        for (int i = 0; i < fade; i++)
        {
            data[start + i] *= 1f - i / (float)fade;
        }
    }

    private static AudioClip CreateClip(string name, float[] samples)
    {
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
