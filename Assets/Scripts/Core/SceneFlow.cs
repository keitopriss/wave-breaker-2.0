using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Perpindahan antar scene menu dan run. Nama scene harus ada di Build Settings
/// (diatur otomatis oleh MainMenuSceneSetup / Tools > Wave Breaker > Setup Main Menu).
/// Semua helper mengembalikan false kalau scene belum terdaftar, supaya game
/// tidak menampilkan error merah tetapi memberi warning yang jelas.
/// </summary>
public static class SceneFlow
{
    public const string MenuSceneName = "MainMenu";
    public const string GameSceneName = "SampleScene";

    /// <summary>Kembali ke title screen. TimeScale baru direset kalau load berhasil.</summary>
    public static bool LoadMainMenu()
    {
        return LoadScene(MenuSceneName);
    }

    /// <summary>Mulai run baru memakai loadout yang dipilih di menu.</summary>
    public static bool StartRun()
    {
        return LoadScene(GameSceneName);
    }

    public static void QuitGame()
    {
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static bool LoadScene(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning(
                "[SceneFlow] Scene '" + sceneName + "' belum terdaftar di Build Settings. " +
                "Jalankan menu Tools > Wave Breaker > Setup Main Menu di Unity Editor, " +
                "lalu coba lagi.");
            return false;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
        return true;
    }
}

/// <summary>
/// Pilihan karakter dan senjata untuk run berikutnya.
/// Indeks 0 = bawaan; pilihan disimpan statis selama sesi Play.
/// </summary>
public static class LoadoutSelection
{
    public static int CharacterIndex { get; set; }
    public static int WeaponIndex { get; set; }

    /// <summary>Indeks arena yang dipilih di menu (0 = Arena 1).</summary>
    public static int ArenaIndex { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        CharacterIndex = 0;
        WeaponIndex = 0;
        ArenaIndex = 0;
    }
}

/// <summary>
/// Status unlock karakter dan senjata yang dibeli dengan koin.
/// Disimpan di PlayerPrefs supaya tetap terbuka setelah game ditutup.
/// Indeks 0 (Jake & Pistol) selalu terbuka.
/// </summary>
public static class PlayerUnlocks
{
    private const string CharacterKey = "wavebreaker.unlock.char";
    private const string WeaponKey = "wavebreaker.unlock.weapon";
    private const string ArenaKey = "wavebreaker.unlock.arena";
    private const string RoseMigrationKey = "wavebreaker.unlock.migratedRose";

    private static bool roseMigrationDone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRoseMigrationFlag()
    {
        roseMigrationDone = false;
    }

    /// <summary>
    /// Migrasi sekali jalan setelah Rose disisipkan di indeks 2:
    /// sebelum Rose ada, wavebreaker.unlock.char2 milik Scarlett. Salin ke
    /// char3 (Scarlett baru), lalu kosongkan char2 supaya Rose mulai terkunci.
    /// Kalau char3 sudah terbuka (mis. unlock semua dari menu Toko),
    /// char2 dianggap milik Rose dan dibiarkan.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void MigrateRoseUnlock()
    {
        if (roseMigrationDone) return;
        roseMigrationDone = true;

        if (PlayerPrefs.GetInt(RoseMigrationKey, 0) == 1) return;

        bool oldChar2 = PlayerPrefs.GetInt(CharacterKey + 2, 0) == 1;
        bool newChar3 = PlayerPrefs.GetInt(CharacterKey + 3, 0) == 1;

        if (oldChar2 && !newChar3)
        {
            PlayerPrefs.SetInt(CharacterKey + 3, 1);
            PlayerPrefs.DeleteKey(CharacterKey + 2);
        }

        PlayerPrefs.SetInt(RoseMigrationKey, 1);
        PlayerPrefs.Save();
    }

    public static bool IsCharacterUnlocked(int index)
    {
        return index <= 0 || PlayerPrefs.GetInt(CharacterKey + index, 0) == 1;
    }

    public static bool IsWeaponUnlocked(int index)
    {
        return index <= 0 || PlayerPrefs.GetInt(WeaponKey + index, 0) == 1;
    }

    public static void UnlockCharacter(int index)
    {
        if (index <= 0) return;
        PlayerPrefs.SetInt(CharacterKey + index, 1);
        PlayerPrefs.Save();
    }

    public static void UnlockWeapon(int index)
    {
        if (index <= 0) return;
        PlayerPrefs.SetInt(WeaponKey + index, 1);
        PlayerPrefs.Save();
    }

    /// <summary>Arena 1 (indeks 0) selalu terbuka; arena lain terbuka permanen setelah ditamatkan.</summary>
    public static bool IsArenaUnlocked(int index)
    {
        return index <= 0 || PlayerPrefs.GetInt(ArenaKey + index, 0) == 1;
    }

    public static void UnlockArena(int index)
    {
        if (index <= 0) return;
        PlayerPrefs.SetInt(ArenaKey + index, 1);
        PlayerPrefs.Save();
    }
}
