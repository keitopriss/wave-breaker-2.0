using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pemutar SFX terpusat untuk menu dan gameplay. Satu instance
/// DontDestroyOnLoad dengan pool AudioSource; clip dimuat dari
/// Resources/Audio/Sfx (sumber: pack audio Kenney berlisensi CC0,
/// lihat Assets/Resources/Audio/CREDITS.txt).
///
/// Pakai lewat GameAudio.Play("nama_event"), mis. "ui_click", "shoot_rifle",
/// "coin_pickup". File boleh punya varian dengan akhiran "_v0", "_v1", dst;
/// salah satu varian dipilih acak. Event yang tidak punya clip dibiarkan
/// senyap (peringatan sekali saja), jadi hook aman dipasang di mana pun.
/// </summary>
public class GameAudio : MonoBehaviour
{
    public static GameAudio Instance { get; private set; }

    private const string SfxFolder = "Audio/Sfx";
    private const int VoiceCountDefault = 16;
    private const string SfxVolumePrefsKey = "wavebreaker.settings.sfxVolume";

    // Volume master dari menu Options (0..1), tersimpan di PlayerPrefs.
    private static float masterVolume = 1f;

    /// <summary>Volume master SFX saat ini (0..1).</summary>
    public static float MasterVolume => masterVolume;

    /// <summary>Atur volume master SFX dan simpan permanen (dipakai slider Options).</summary>
    public static void SetMasterVolume(float value)
    {
        masterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxVolumePrefsKey, masterVolume);
        PlayerPrefs.Save();
    }

    private static readonly Dictionary<string, float> Volumes = new Dictionary<string, float>
    {
        { "ui_tick", 0.35f }, { "ui_click", 0.6f }, { "ui_back", 0.55f },
        { "ui_confirm", 0.7f }, { "ui_error", 0.7f }, { "ui_buy", 0.8f },
        { "ui_page", 0.5f }, { "ui_pause_open", 0.6f }, { "ui_pause_close", 0.5f },
        { "shoot_pistol", 0.5f }, { "shoot_shotgun", 0.9f }, { "shoot_rifle", 0.35f },
        { "shoot_sniper", 0.95f },
        { "reload_start", 0.6f }, { "reload_done", 0.6f }, { "dash", 0.5f },
        { "footstep", 0.10f },
        { "enemy_hit", 0.4f }, { "enemy_die", 0.55f }, { "enemy_die_heavy", 0.8f },
        { "boss_die", 1f }, { "slam", 0.9f }, { "ghost_teleport", 0.35f },
        { "enemy_cast", 0.25f }, { "flame_wave", 0.5f },
        { "player_hit", 0.85f }, { "player_die", 1f },
        { "coin_pickup", 0.4f }, { "xp_pickup", 0.18f },
        { "phase_advance", 0.7f }, { "level_up", 0.6f }, { "upgrade_pick", 0.8f },
        { "boss_warning", 1f }, { "game_win", 1f }, { "game_lose", 0.95f },
    };

    // Jeda minimum antar pemanggilan event yang sama (detik, unscaled Time).
    private static readonly Dictionary<string, float> Throttles = new Dictionary<string, float>
    {
        { "ui_tick", 0.04f },
        { "shoot_pistol", 0.035f }, { "shoot_shotgun", 0.035f }, { "shoot_rifle", 0.035f },
        { "footstep", 0.12f },
        { "enemy_hit", 0.045f }, { "enemy_cast", 0.08f },
        { "coin_pickup", 0.05f }, { "xp_pickup", 0.08f },
    };

    // Jingle dimainkan pada pitch persis (tanpa jitter/random) supaya melodinya utuh.
    private static readonly HashSet<string> NoJitter = new HashSet<string>
    {
        "phase_advance", "level_up", "game_win", "game_lose",
    };

    private static readonly Dictionary<string, List<AudioClip>> Clips =
        new Dictionary<string, List<AudioClip>>();
    private static readonly Dictionary<string, float> LastPlay =
        new Dictionary<string, float>();
    private static readonly HashSet<string> WarnedMissing = new HashSet<string>();
    private static bool clipsLoaded;

    private readonly List<AudioSource> voices = new List<AudioSource>();
    private int roundRobin;
    private bool setupDone;

    public int VoiceCount => voices.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        Clips.Clear();
        LastPlay.Clear();
        WarnedMissing.Clear();
        clipsLoaded = false;
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumePrefsKey, 1f));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureCreated()
    {
        if (Instance == null) CreateInstance();
    }

    private static GameAudio CreateInstance()
    {
        var go = new GameObject("GameAudio");
        var audio = go.AddComponent<GameAudio>();
        audio.EnsureSetup();
        return Instance != null ? Instance : audio;
    }

    /// <summary>Mainkan SFX berdasarkan nama event (file di Resources/Audio/Sfx).</summary>
    public static void Play(string eventName, float pitchScale = 1f, float volumeScale = 1f)
    {
        if (string.IsNullOrEmpty(eventName)) return;

        GameAudio instance = Instance;
        if (instance == null) instance = CreateInstance();
        if (instance == null) return;

        instance.PlayInternal(eventName, pitchScale, volumeScale);
    }

    /// <summary>True kalau ada minimal satu clip untuk event ini (dipakai tes/preview).</summary>
    public bool HasClip(string eventName)
    {
        EnsureClips();
        return !string.IsNullOrEmpty(eventName) &&
               Clips.TryGetValue(eventName, out List<AudioClip> list) && list.Count > 0;
    }

    private void Awake()
    {
        EnsureSetup();
    }

    private void EnsureSetup()
    {
        if (setupDone) return;

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (Application.isPlaying) DontDestroyOnLoad(gameObject);

        for (int i = 0; i < VoiceCountDefault; i++)
        {
            var voice = new GameObject("Voice" + i);
            voice.transform.SetParent(transform, false);
            voices.Add(voice.AddComponent<AudioSource>());
        }

        EnsureClips();
        setupDone = true;
    }

    private static void EnsureClips()
    {
        if (clipsLoaded) return;
        clipsLoaded = true;

        AudioClip[] all = Resources.LoadAll<AudioClip>(SfxFolder);
        for (int i = 0; i < all.Length; i++)
        {
            AudioClip clip = all[i];
            if (clip == null) continue;

            string key = BaseEventName(clip.name);
            if (!Clips.TryGetValue(key, out List<AudioClip> list))
            {
                list = new List<AudioClip>();
                Clips[key] = list;
            }
            if (!list.Contains(clip)) list.Add(clip);
        }
    }

    /// <summary>"shoot_rifle_v1" -> "shoot_rifle"; nama lain dipakai apa adanya.</summary>
    private static string BaseEventName(string clipName)
    {
        int len = clipName.Length;
        if (len >= 3 && clipName[len - 3] == '_' && clipName[len - 2] == 'v' &&
            char.IsDigit(clipName[len - 1]))
        {
            return clipName.Substring(0, len - 3);
        }

        return clipName;
    }

    private void PlayInternal(string eventName, float pitchScale, float volumeScale)
    {
        EnsureSetup();
        if (setupDone == false) return; // sudah dihancurkan sebagai duplikat

        EnsureClips();

        if (!Clips.TryGetValue(eventName, out List<AudioClip> variants) || variants.Count == 0)
        {
            if (WarnedMissing.Add(eventName))
                Debug.LogWarning("[GameAudio] Clip tidak ditemukan untuk event: " + eventName);
            return;
        }

        float now = Time.unscaledTime;
        float interval = Throttles.TryGetValue(eventName, out float throttle) ? throttle : 0.03f;
        if (LastPlay.TryGetValue(eventName, out float last) && now - last < interval) return;
        LastPlay[eventName] = now;

        AudioClip clip = variants[Random.Range(0, variants.Count)];

        AudioSource voice = voices[roundRobin % voices.Count];
        roundRobin++;

        float jitter = NoJitter.Contains(eventName) ? 1f : Random.Range(0.94f, 1.06f);
        voice.pitch = Mathf.Clamp(pitchScale * jitter, 0.1f, 3f);
        float volume = Volumes.TryGetValue(eventName, out float vol) ? vol : 0.7f;
        voice.volume = Mathf.Clamp01(volume * volumeScale * masterVolume);
        voice.PlayOneShot(clip);
    }
}
