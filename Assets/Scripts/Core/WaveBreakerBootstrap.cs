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

    /// <summary>Indeks karakter Rose di menu (2 = Rose, setelah Valentine).</summary>
    public const int RoseIndex = 2;

    /// <summary>Indeks karakter Scarlett di menu (3 = Scarlett).</summary>
    public const int ScarlettIndex = 3;

    /// <summary>Skill Rose: kecepatan gerak +25% (menumpuk dengan upgrade MOVE SPEED).</summary>
    public const float RoseSpeedMultiplier = 1.25f;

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

        // Arena chapter: pilih definisi, pasang prefab (atau bangun fallback),
        // lalu pindahkan player ke tengah arena tersebut.
        ArenaDefinition arenaDef = SetupArena(player);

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
        else if (LoadoutSelection.CharacterIndex == RoseIndex)
        {
            // Rose: skill berjalan cepat (+25%) + model & animasi khusus.
            // Menumpuk dengan upgrade MOVE SPEED karena keduanya mengalikan moveSpeed.
            movement.MultiplyMoveSpeed(RoseSpeedMultiplier);

            // Clip + AnimatorOverrideController khusus Rose (dibuat oleh
            // RoseAnimSetup di Editor). Kalau asetnya belum ada, PlayerSkin
            // tetap memetakan sprite Jake ke sprite Rose sebagai cadangan.
            var roseController = Resources.Load<RuntimeAnimatorController>("Rose/RosePlayer");
            var roseAnimator = player.GetComponent<Animator>();
            if (roseAnimator != null && roseController != null)
                roseAnimator.runtimeAnimatorController = roseController;

            var roseSkin = player.GetComponent<PlayerSkin>();
            if (roseSkin == null) roseSkin = player.AddComponent<PlayerSkin>();
            roseSkin.Configure("Rose", "rose_");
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

        if (arenaDef != null) ApplyArenaCamera(cam, arenaDef, player.transform);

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

        if (cam.GetComponentInChildren<BossWarningUI>(true) == null)
        {
            var warningGo = new GameObject("BossWarningUI");
            warningGo.transform.SetParent(cam.transform, false);
            warningGo.AddComponent<BossWarningUI>();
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

    private static ArenaDefinition SetupArena(GameObject player)
    {
        ArenaDefinition def = ArenaCatalog.GetUnlockedOrDefault(LoadoutSelection.ArenaIndex);
        if (def == null) return null;

        ArenaCatalog.Active = def;

        // Scene gameplay lama masih menyimpan arena bawaan ("Arena").
        // Nonaktifkan dulu supaya FindAnyObjectByType tidak memilih arena lama,
        // lalu hancurkan di akhir frame.
        var legacy = GameObject.Find("Arena");
        if (legacy != null)
        {
            legacy.SetActive(false);
            Object.Destroy(legacy);
        }

        GameObject arenaRoot = null;
        if (!string.IsNullOrEmpty(def.PrefabResource))
        {
            var prefab = Resources.Load<GameObject>(def.PrefabResource);
            if (prefab != null) arenaRoot = Object.Instantiate(prefab);
        }

        // Fallback kalau prefab belum dibuat oleh Tools > Wave Breaker > Setup Arena.
        if (arenaRoot == null) arenaRoot = ArenaFactory.BuildRuntime(def);
        if (arenaRoot == null) return def;

        arenaRoot.name = "Arena";
        arenaRoot.transform.position = Vector3.zero;

        var manager = arenaRoot.GetComponentInChildren<ArenaManager>();
        if (manager == null)
            manager = arenaRoot.AddComponent<ArenaManager>();

        // Prefab seharusnya sudah membawa spawn point; kalau kosong/beda,
        // pindahkan ulang player tetap aman di tengah arena.
        if (manager.SpawnPoints == null || manager.SpawnPoints.Length == 0)
        {
            var spawnGroup = arenaRoot.transform.Find("SpawnPoints");
            if (spawnGroup != null)
            {
                var points = new Transform[spawnGroup.childCount];
                for (int i = 0; i < points.Length; i++) points[i] = spawnGroup.GetChild(i);
                manager.Configure(def.Size, def.Center, points);
            }
        }

        ArenaProps.Invalidate();

        player.transform.position = new Vector3(def.Center.x, def.Center.y, player.transform.position.z);

        return def;
    }

    private static void ApplyArenaCamera(Camera cam, ArenaDefinition def, Transform player)
    {
        cam.orthographic = true;
        cam.backgroundColor = def.BackgroundColor;

        var follow = cam.GetComponent<CameraFollow>();
        if (follow != null) follow.enabled = false;

        var arenaCamera = cam.GetComponent<ArenaCamera>();
        if (arenaCamera == null) arenaCamera = cam.gameObject.AddComponent<ArenaCamera>();
        arenaCamera.ConfigureArena(def.Size, def.Center, def.CameraZoom, player);
    }
}
