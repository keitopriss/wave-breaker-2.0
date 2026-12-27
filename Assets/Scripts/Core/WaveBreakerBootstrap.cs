using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Memasang sistem HP, level, XP orb, dan HUD secara otomatis saat Play,
/// supaya tidak perlu setup scene manual. Kalau objeknya sudah ada,
/// bootstrap tidak menggandakan.
///
/// Setup dijalankan untuk scene pertama (AfterSceneLoad) DAN setiap scene
/// gameplay yang dimuat belakangan (mis. MULAI dari menu, ULANGI RUN, COBA LAGI).
/// Tanpa hook sceneLoaded, run yang dimulai lewat LoadScene tidak punya HUD.
/// </summary>
public static class WaveBreakerBootstrap
{
    /// <summary>Indeks karakter Valentine di menu (0 = Jake, 1 = Valentine).</summary>
    public const int ValentineIndex = 1;

    /// <summary>Indeks karakter Scarlett di menu (2 = Scarlett).</summary>
    public const int ScarlettIndex = 2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterSceneHook()
    {
        // Domain reload bisa dimatikan (Enter Play Mode Options), jadi lepaskan
        // dulu supaya handler tidak menumpuk antar sesi Play.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Setup();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Setup()
    {
        // Sesi Play baru tidak boleh mewarisi pause dari sesi sebelumnya.
        Time.timeScale = 1f;

        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        if (movement == null) return;

        var player = movement.gameObject;

        if (player.GetComponent<PlayerHealth>() == null)
            player.AddComponent<PlayerHealth>();

        if (player.GetComponent<PlayerLevel>() == null)
            player.AddComponent<PlayerLevel>();

        // Loadout dari menu: statistik senjata + skill karakter.
        var weapon = Object.FindAnyObjectByType<WeaponController>();
        if (weapon != null) weapon.ApplyLoadout(LoadoutSelection.WeaponIndex);

        if (LoadoutSelection.CharacterIndex == ValentineIndex)
        {
            if (player.GetComponent<ValentineGhostSkill>() == null)
                player.AddComponent<ValentineGhostSkill>();

            if (player.GetComponent<ValentineSkin>() == null)
                player.AddComponent<ValentineSkin>();
        }
        else if (LoadoutSelection.CharacterIndex == ScarlettIndex)
        {
            // Scarlett: gelombang api tiap tembakan ke-3 + model & animasi khusus.
            if (player.GetComponent<ScarlettSkill>() == null)
                player.AddComponent<ScarlettSkill>();

            // Clip + AnimatorOverrideController khusus Scarlett (dibuat oleh
            // ScarlettAnimSetup di Editor). Kalau asetnya belum ada, PlayerSkin
            // tetap memetakan sprite Jake ke sprite Scarlett sebagai cadangan.
            var scarlettController = Resources.Load<RuntimeAnimatorController>("Scarlett/ScarlettPlayer");
            var animator = player.GetComponent<Animator>();
            if (animator != null && scarlettController != null)
                animator.runtimeAnimatorController = scarlettController;

            var skin = player.GetComponent<PlayerSkin>();
            if (skin == null) skin = player.AddComponent<PlayerSkin>();
            skin.Configure("Scarlett", "scarlett_");
        }

        var cam = Camera.main;
        if (cam == null) return;

        if (cam.GetComponent<CameraShake>() == null)
            cam.gameObject.AddComponent<CameraShake>();

        if (cam.GetComponentInChildren<ScreenHud>(true) == null)
        {
            var hudGo = new GameObject("ScreenHud");
            hudGo.transform.SetParent(cam.transform, false);
            hudGo.AddComponent<ScreenHud>();
        }

        if (cam.GetComponentInChildren<LevelUpUI>(true) == null)
        {
            var uiGo = new GameObject("LevelUpUI");
            uiGo.transform.SetParent(cam.transform, false);
            uiGo.AddComponent<LevelUpUI>();
        }

        if (cam.GetComponentInChildren<BuffMenuUI>(true) == null)
        {
            var buffGo = new GameObject("BuffMenuUI");
            buffGo.transform.SetParent(cam.transform, false);
            buffGo.AddComponent<BuffMenuUI>();
        }

        if (cam.GetComponentInChildren<CoinHud>(true) == null)
        {
            var coinGo = new GameObject("CoinHud");
            coinGo.transform.SetParent(cam.transform, false);
            coinGo.AddComponent<CoinHud>();
        }

        if (cam.GetComponentInChildren<PauseMenuUI>(true) == null)
        {
            var pauseGo = new GameObject("PauseMenuUI");
            pauseGo.transform.SetParent(cam.transform, false);
            pauseGo.AddComponent<PauseMenuUI>();
        }

        if (cam.GetComponentInChildren<GameOverUI>(true) == null)
        {
            var gameOverGo = new GameObject("GameOverUI");
            gameOverGo.transform.SetParent(cam.transform, false);
            gameOverGo.AddComponent<GameOverUI>();
        }

        if (cam.GetComponentInChildren<BossHud>(true) == null)
        {
            var bossHudGo = new GameObject("BossHud");
            bossHudGo.transform.SetParent(cam.transform, false);
            bossHudGo.AddComponent<BossHud>();
        }

        if (Object.FindAnyObjectByType<RunProgress>() == null)
        {
            var runGo = new GameObject("RunProgress");
            runGo.AddComponent<RunProgress>();
        }

        if (Object.FindAnyObjectByType<CoinWallet>() == null)
        {
            var walletGo = new GameObject("CoinWallet");
            walletGo.AddComponent<CoinWallet>();
        }

        if (Object.FindAnyObjectByType<EnemySpawner>() == null)
        {
            var spawnGo = new GameObject("EnemySpawner");
            spawnGo.AddComponent<EnemySpawner>();
        }

        if (Object.FindAnyObjectByType<BossSpawner>() == null)
        {
            var bossSpawnGo = new GameObject("BossSpawner");
            bossSpawnGo.AddComponent<BossSpawner>();
        }
    }
}
