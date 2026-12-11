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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        CharacterIndex = 0;
        WeaponIndex = 0;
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
}
