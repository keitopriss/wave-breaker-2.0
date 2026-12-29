using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Membuat scene MainMenu (kamera + MainMenuUI) dan mengatur urutan
/// Build Settings: MainMenu index 0, SampleScene index 1.
///
/// Setup berjalan otomatis sekali setelah Unity selesai compile, dan juga bisa
/// dijalankan manual lewat menu: Tools > Wave Breaker > Setup Main Menu
/// </summary>
public static class MainMenuSceneSetup
{
    private const string ScenesFolder = "Assets/Scenes";
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Scenes/SampleScene.unity";
    private const string JakeSpritePath =
        "Assets/PLAYER/The Male adventurer - Free/Idle/idle_down.png";
    private const string JakeSpriteName = "idle_down_0";
    private const string ValentineSpritePath = "Assets/Resources/Valentine/valentine_idle_down.png";
    private const string ValentineSpriteName = "valentine_idle_down_0";
    private const string ScarlettSpritePath = "Assets/Resources/Scarlett/scarlett_idle_down.png";
    private const string ScarlettSpriteName = "scarlett_idle_down_0";
    private const string RoseSpritePath = "Assets/Resources/Rose/rose_idle_down.png";
    private const string RoseSpriteName = "rose_idle_down_0";
    // Versi dinaikkan supaya scene menu lama otomatis diisi field rosePortrait
    // dan array jakeIdleFrames (animasi idle potret 8 frame).
    private const string PortraitSessionKey = "WaveBreaker.MainMenu.PortraitChecked.v3";

    /// <summary>
    /// Dipanggil setiap kali domain reload selesai. Scene menu hanya dibuat kalau
    /// memang belum ada / belum terdaftar, jadi tidak mengganggu kerja di Editor.
    /// </summary>
    [InitializeOnLoadMethod]
    private static void QueueAutoSetup()
    {
        EditorApplication.delayCall += TryAutoSetup;
    }

    private static void TryAutoSetup()
    {
        // Jangan sentuh apa pun saat Editor sedang sibuk atau sedang Play.
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            // Coba lagi setelah keluar dari Play Mode.
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryAutoSetup;
            return;
        }

        bool sceneExists = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) != null;
        bool sceneRegistered = IsRegisteredInBuildSettings(MenuScenePath);
        bool portraitChecked = SessionState.GetBool(PortraitSessionKey, false);

        if (sceneExists && sceneRegistered && portraitChecked) return;

        Debug.Log("[MainMenuSceneSetup] Auto-setup: menyiapkan scene menu dan Build Settings...");

        try
        {
            EnsureFolder();
            if (!sceneExists) CreateMenuScene();
            else if (!portraitChecked) AssignPortraitToExistingScene();

            ConfigureBuildSettings();
            SessionState.SetBool(PortraitSessionKey, true);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[MainMenuSceneSetup] Auto-setup selesai. MainMenu = index 0, SampleScene = index 1.");
        }
        catch (System.Exception error)
        {
            Debug.LogWarning(
                "[MainMenuSceneSetup] Auto-setup gagal: " + error.Message +
                " Jalankan manual: Tools > Wave Breaker > Setup Main Menu");
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;

        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.delayCall += TryAutoSetup;
    }

    [MenuItem("Tools/Wave Breaker/Setup Main Menu")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[MainMenuSceneSetup] Keluar dari Play Mode dulu sebelum setup scene menu.");
            return;
        }

        EnsureFolder();
        CreateMenuScene();
        AssignPortraitToExistingScene();
        ConfigureBuildSettings();

        SessionState.SetBool(PortraitSessionKey, true);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[MainMenuSceneSetup] Selesai: MainMenu.unity dibuat dan Build Settings diatur (MainMenu = 0, SampleScene = 1).");
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(ScenesFolder))
            AssetDatabase.CreateFolder("Assets", "Scenes");
    }

    /// <summary>
    /// Membuat scene menu secara additive supaya scene yang sedang dibuka
    /// (misalnya SampleScene) tidak ikut tertutup atau berubah.
    /// </summary>
    private static void CreateMenuScene()
    {
        Scene loadedMenu = SceneManager.GetSceneByPath(MenuScenePath);
        if (loadedMenu.IsValid() && loadedMenu.isLoaded)
        {
            Debug.Log("[MainMenuSceneSetup] Scene menu sedang terbuka; tidak dibuat ulang.");
            return;
        }

        Scene previousActive = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

        var cameraGo = new GameObject("Main Camera");
        SceneManager.MoveGameObjectToScene(cameraGo, scene);
        cameraGo.tag = "MainCamera";

        var camera = cameraGo.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 6f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(12, 10, 22, 255);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;
        cameraGo.transform.position = new Vector3(0f, 0f, -10f);

        cameraGo.AddComponent<AudioListener>();

        var menuGo = new GameObject("MainMenuUI");
        SceneManager.MoveGameObjectToScene(menuGo, scene);
        menuGo.transform.SetParent(cameraGo.transform, false);

        var menuUi = menuGo.AddComponent<MainMenuUI>();
        AssignPortrait(menuUi);

        EditorSceneManager.SaveScene(scene, MenuScenePath);
        EditorSceneManager.CloseScene(scene, true);

        if (previousActive.IsValid() && previousActive.isLoaded)
            SceneManager.SetActiveScene(previousActive);

        Selection.activeGameObject = null;
        Debug.Log("[MainMenuSceneSetup] Scene menu dibuat: " + MenuScenePath);
    }

    /// <summary>
    /// Menaruh potret Jake ke MainMenuUI yang sudah ada (scene lama yang dibuat
    /// sebelum sprite-nya tersedia). Scene dibuka additive lalu ditutup lagi.
    /// </summary>
    private static void AssignPortraitToExistingScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) == null) return;

        Scene menuScene = SceneManager.GetSceneByPath(MenuScenePath);
        bool openedHere = false;

        if (!menuScene.IsValid() || !menuScene.isLoaded)
        {
            menuScene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Additive);
            openedHere = true;
        }

        bool changed = false;

        foreach (var root in menuScene.GetRootGameObjects())
        {
            var ui = root.GetComponentInChildren<MainMenuUI>(true);
            if (ui == null) continue;

            changed = AssignPortrait(ui);
            break;
        }

        if (changed)
        {
            EditorSceneManager.SaveScene(menuScene);
            Debug.Log("[MainMenuSceneSetup] Potret Jake dipasang ke " + MenuScenePath + ".");
        }

        if (openedHere) EditorSceneManager.CloseScene(menuScene, true);
    }

    /// <summary>Assign sprite idle Jake, Valentine, Rose & Scarlett ke field potret menu.</summary>
    private static bool AssignPortrait(MainMenuUI ui)
    {
        if (ui == null) return false;

        bool changed = false;
        var serialized = new SerializedObject(ui);

        AssignSpriteField(serialized, "jakePortrait", LoadJakeSprite());
        AssignSpriteArrayField(serialized, "jakeIdleFrames", LoadJakeIdleFrames());
        AssignSpriteField(serialized, "valentinePortrait", LoadValentineSprite());
        AssignSpriteField(serialized, "rosePortrait", LoadSpriteAtPath(RoseSpritePath, RoseSpriteName));
        AssignSpriteField(serialized, "scarlettPortrait", LoadSpriteAtPath(ScarlettSpritePath, ScarlettSpriteName));

        // AssignSpriteField melaporkan perubahan lewat properti; cek dirty.
        changed = serialized.hasModifiedProperties;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        serialized.Dispose();
        return changed;
    }

    private static void AssignSpriteField(SerializedObject serialized, string field, Sprite sprite)
    {
        if (sprite == null) return;

        SerializedProperty property = serialized.FindProperty(field);
        if (property == null) return;
        if (property.objectReferenceValue == sprite) return;

        property.objectReferenceValue = sprite;
    }

    private static void AssignSpriteArrayField(SerializedObject serialized, string field, Sprite[] sprites)
    {
        if (sprites == null || sprites.Length == 0) return;

        SerializedProperty property = serialized.FindProperty(field);
        if (property == null || !property.isArray) return;

        bool same = property.arraySize == sprites.Length;
        if (same)
        {
            for (int i = 0; i < sprites.Length; i++)
            {
                if (property.GetArrayElementAtIndex(i).objectReferenceValue != sprites[i])
                {
                    same = false;
                    break;
                }
            }
        }
        if (same) return;

        property.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }

    /// <summary>Ambil 8 frame idle Jake (idle_down_0..7) berurutan dari sheet-nya.</summary>
    private static Sprite[] LoadJakeIdleFrames()
    {
        const string prefix = "idle_down_";
        var frames = new Sprite[8];

        Object[] assets = AssetDatabase.LoadAllAssetRepresentationsAtPath(JakeSpritePath);
        foreach (var asset in assets)
        {
            if (asset is not Sprite sprite) continue;
            if (!sprite.name.StartsWith(prefix)) continue;

            string suffix = sprite.name.Substring(prefix.Length);
            if (int.TryParse(suffix, out int index) && index >= 0 && index < frames.Length)
                frames[index] = sprite;
        }

        for (int i = 0; i < frames.Length; i++)
        {
            if (frames[i] != null) continue;

            Debug.LogWarning("[MainMenuSceneSetup] Frame idle Jake " + i +
                " tidak ditemukan di " + JakeSpritePath);
            return null;
        }

        return frames;
    }

    /// <summary>Muat sprite (Single) di path tertentu, fallback sprite pertama.</summary>
    private static Sprite LoadSpriteAtPath(string path, string spriteName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetRepresentationsAtPath(path);
        Sprite fallback = null;

        foreach (var asset in assets)
        {
            if (asset is not Sprite sprite) continue;

            if (sprite.name == spriteName) return sprite;
            fallback ??= sprite;
        }

        return fallback;
    }

    private static Sprite LoadValentineSprite()
    {
        Object[] assets = AssetDatabase.LoadAllAssetRepresentationsAtPath(ValentineSpritePath);
        Sprite fallback = null;

        foreach (var asset in assets)
        {
            if (asset is not Sprite sprite) continue;

            if (sprite.name == ValentineSpriteName) return sprite;
            fallback ??= sprite;
        }

        return fallback;
    }

    private static Sprite LoadJakeSprite()
    {
        Object[] assets = AssetDatabase.LoadAllAssetRepresentationsAtPath(JakeSpritePath);
        Sprite fallback = null;

        foreach (var asset in assets)
        {
            if (asset is not Sprite sprite) continue;

            if (sprite.name == JakeSpriteName) return sprite;
            fallback ??= sprite;
        }

        if (fallback == null)
            Debug.LogWarning("[MainMenuSceneSetup] Sprite Jake tidak ditemukan di " + JakeSpritePath);

        return fallback;
    }

    private static bool IsRegisteredInBuildSettings(string scenePath)
    {
        foreach (var existing in EditorBuildSettings.scenes)
        {
            if (existing != null && existing.path == scenePath && existing.enabled) return true;
        }

        return false;
    }

    private static void ConfigureBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MenuScenePath, true)
        };

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) != null)
            scenes.Add(new EditorBuildSettingsScene(GameScenePath, true));
        else
            Debug.LogWarning("[MainMenuSceneSetup] SampleScene tidak ditemukan; scene game belum masuk Build Settings.");

        // Pertahankan scene lain yang sudah terdaftar, di belakang dua scene utama.
        foreach (var existing in EditorBuildSettings.scenes)
        {
            if (existing == null || string.IsNullOrEmpty(existing.path)) continue;
            if (existing.path == MenuScenePath || existing.path == GameScenePath) continue;
            scenes.Add(new EditorBuildSettingsScene(existing.path, existing.enabled));
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ------------------------------------------------------------------
    // Alat bantu testing toko (khusus Editor, tidak masuk build)
    // ------------------------------------------------------------------

    private const string CoinKey = "wavebreaker.coins";
    private static readonly string[] UnlockKeys =
    {
        "wavebreaker.unlock.char1",
        "wavebreaker.unlock.char2",
        "wavebreaker.unlock.char3",
        "wavebreaker.unlock.weapon1",
        "wavebreaker.unlock.weapon2",
        "wavebreaker.unlock.weapon3"
    };

    private const string RoseMigrationKey = "wavebreaker.unlock.migratedRose";

    [MenuItem("Tools/Wave Breaker/Toko/Tambah 2000 Koin")]
    private static void AddCoins()
    {
        int coins = PlayerPrefs.GetInt(CoinKey, 0) + 2000;
        PlayerPrefs.SetInt(CoinKey, coins);
        PlayerPrefs.Save();
        Debug.Log("[Toko] Koin sekarang: " + coins);
    }

    [MenuItem("Tools/Wave Breaker/Toko/Buka Semua Karakter & Senjata")]
    private static void UnlockEverything()
    {
        foreach (string key in UnlockKeys) PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.SetInt(RoseMigrationKey, 1);
        PlayerPrefs.Save();
        Debug.Log("[Toko] Valentine, Rose, Scarlett, Shotgun, Rifle, dan Sniper sudah terbuka.");
    }

    [MenuItem("Tools/Wave Breaker/Toko/Reset Koin & Unlock")]
    private static void ResetShop()
    {
        PlayerPrefs.SetInt(CoinKey, 0);
        foreach (string key in UnlockKeys) PlayerPrefs.DeleteKey(key);
        PlayerPrefs.DeleteKey(RoseMigrationKey);
        PlayerPrefs.Save();
        Debug.Log("[Toko] Koin dan unlock direset.");
    }

    [MenuItem("Tools/Wave Breaker/Toko/Reset Rekor")]
    private static void ResetRecord()
    {
        RunRecord.ResetAll();
        Debug.Log("[Toko] Rekor run direset.");
    }
}
