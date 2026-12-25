using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Setup senjata untuk wave breaker 2.0:
/// 1. Import semua sprite senjata (PPU 16, Point, pivot gagang seragam di
///    canvas 28x20: {0.214286, 0.4}) di PLAYER/Weapon dan Resources/Weapon.
/// 2. Membuat prefab peluru dan target dummy.
/// 3. Memasang WeaponPivot + Pistol + MuzzleFlash ke Player.
/// 4. Menaruh 3 target dummy di scene.
/// 5. Memasang AmmoHud (angka 6/6 + ikon peluru) di bawah bar HP.
///
/// Jalankan: Tools > Wave Breaker > Setup Pistol
/// Batch   : -executeMethod WeaponSetup.Run
/// </summary>
public static class WeaponSetup
{
    private const string WeaponFolder = "Assets/PLAYER/Weapon";
    private const string ResourcesWeaponFolder = "Assets/Resources/Weapon";
    private const string PrefabsFolder = "Assets/Prefabs";
    private const string BulletPrefabPath = PrefabsFolder + "/Bullet.prefab";
    private const string DummyPrefabPath = PrefabsFolder + "/TargetDummy.prefab";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const float PixelsPerUnit = 16f;

    // Semua sprite senjata dinormalisasi ke canvas 28x20 dengan gagang di
    // piksel (6, 8 dari kiri-bawah), jadi pivot ternormalisasinya sama semua.
    private static readonly Vector2 WeaponGripPivot = new Vector2(0.214286f, 0.4f);

    private static readonly Dictionary<string, Vector2> Pivots = new Dictionary<string, Vector2>
    {
        { "pistol_side", WeaponGripPivot },
        { "pistol_diag_up", WeaponGripPivot },
        { "pistol_diag_down", WeaponGripPivot },
        { "shotgun_side", WeaponGripPivot },
        { "shotgun_diag_up", WeaponGripPivot },
        { "shotgun_diag_down", WeaponGripPivot },
        { "rifle_side", WeaponGripPivot },
        { "rifle_diag_up", WeaponGripPivot },
        { "rifle_diag_down", WeaponGripPivot },
        { "muzzle_flash", new Vector2(0.5f, 0.5f) },
        { "bullet", new Vector2(0.5f, 0.5f) },
        { "dummy_barrel", new Vector2(0.5f, 0.5f) }
    };

    private static readonly Vector3[] DummyPositions =
    {
        new Vector3(3f, 1f, 0f),
        new Vector3(-3f, -1f, 0f),
        new Vector3(1f, 3f, 0f)
    };

    [MenuItem("Tools/Wave Breaker/Setup Pistol")]
    public static void Run()
    {
        try
        {
            EnsureFolders();
            ConfigureSprites();

            BuildBulletPrefab();
            BuildDummyPrefab();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SetupPlayerWeapon();
            PlaceDummies();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ValidateInternal();

            Debug.Log("[WeaponSetup] Selesai: pistol, peluru, dan target dummy siap.");
        }
        catch (Exception e)
        {
            Debug.LogError("[WeaponSetup] GAGAL: " + e);
            throw;
        }
    }

    [MenuItem("Tools/Wave Breaker/Validate Pistol")]
    public static void Validate()
    {
        if (SceneManager.GetActiveScene().path != ScenePath && !string.IsNullOrEmpty(ScenePath))
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        ValidateInternal();
        Debug.Log("[WeaponSetup] VALIDASI OK - pistol, peluru, dan target dummy lengkap.");
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(WeaponFolder))
            AssetDatabase.CreateFolder("Assets/PLAYER", "Weapon");

        if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            AssetDatabase.CreateFolder("Assets", "Prefabs");
    }

    private static void ConfigureSprites()
    {
        foreach (string folder in new[] { WeaponFolder, ResourcesWeaponFolder })
        {
        foreach (var entry in Pivots)
        {
            string path = folder + "/" + entry.Key + ".png";
            if (!File.Exists(path))
            {
                Debug.LogError("[WeaponSetup] Sprite tidak ditemukan: " + path);
                continue;
            }

            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogError("[WeaponSetup] Bukan TextureImporter: " + path);
                continue;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = entry.Value;
            settings.filterMode = FilterMode.Point;
            importer.SetTextureSettings(settings);

            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        }

        AssetDatabase.Refresh();
    }

    private static void BuildBulletPrefab()
    {
        string path = BulletPrefabPath;
        DeleteAssetSafe(path);

        var go = new GameObject("Bullet");
        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = LoadSprite("bullet");
        spriteRenderer.sortingOrder = 10;

        var body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var collider = go.AddComponent<CircleCollider2D>();
        collider.radius = 0.09f;
        collider.isTrigger = true;

        go.AddComponent<Bullet>();

        PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        AssetDatabase.ImportAsset(path);
    }

    private static void BuildDummyPrefab()
    {
        string path = DummyPrefabPath;
        DeleteAssetSafe(path);

        var go = new GameObject("TargetDummy");
        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = LoadSprite("dummy_barrel");

        var collider = go.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(0.72f, 0.95f);
        collider.offset = Vector2.zero;

        go.AddComponent<TargetDummy>();

        PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        AssetDatabase.ImportAsset(path);
    }

    private static void SetupPlayerWeapon()
    {
        var player = GameObject.Find("Player");
        if (player == null)
            throw new Exception("[WeaponSetup] GameObject 'Player' tidak ditemukan.");

        var bulletPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath);
        var bulletPrefab = bulletPrefabGo != null ? bulletPrefabGo.GetComponent<Bullet>() : null;
        if (bulletPrefab == null)
            throw new Exception("[WeaponSetup] Prefab Bullet tidak bisa dimuat.");

        var existing = player.transform.Find("WeaponPivot");
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing.gameObject);

        var pivot = new GameObject("WeaponPivot").transform;
        pivot.SetParent(player.transform, false);
        pivot.localPosition = new Vector3(0.31f, -0.25f, 0f);

        var pistol = new GameObject("Pistol");
        pistol.transform.SetParent(pivot, false);

        var pistolRenderer = pistol.AddComponent<SpriteRenderer>();
        pistolRenderer.sprite = LoadSprite("pistol_side");
        pistolRenderer.sortingOrder = 1;

        var weapon = pistol.AddComponent<WeaponController>();

        var flash = new GameObject("MuzzleFlash");
        flash.transform.SetParent(pivot, false);

        var flashRenderer = flash.AddComponent<SpriteRenderer>();
        flashRenderer.sprite = LoadSprite("muzzle_flash");
        flashRenderer.sortingOrder = 2;
        flashRenderer.enabled = false;

        var serialized = new SerializedObject(weapon);
        AssignReference(serialized, "player", player.GetComponent<PlayerMovement>());
        AssignReference(serialized, "weaponPivot", pivot);
        AssignReference(serialized, "weaponRenderer", pistolRenderer);
        AssignReference(serialized, "flashRenderer", flashRenderer);
        AssignReference(serialized, "spriteSide", LoadSprite("pistol_side"));
        AssignReference(serialized, "spriteDiagUp", LoadSprite("pistol_diag_up"));
        AssignReference(serialized, "spriteDiagDown", LoadSprite("pistol_diag_down"));
        AssignReference(serialized, "bulletPrefab", bulletPrefab);
        SetInt(serialized, "magazineSize", 6);
        SetFloat(serialized, "reloadTime", 1.5f);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        SetupAmmoHud(weapon);
    }

    private static void SetupAmmoHud(WeaponController weapon)
    {
        foreach (var old in UnityEngine.Object.FindObjectsByType<AmmoHud>(FindObjectsInactive.Include))
        {
            if (old != null)
                UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        var cam = Camera.main;

        var hudGo = new GameObject("AmmoHud");
        if (cam != null) hudGo.transform.SetParent(cam.transform, false);

        var hud = hudGo.AddComponent<AmmoHud>();

        var serialized = new SerializedObject(hud);
        AssignReference(serialized, "weapon", weapon);
        SetFloat(serialized, "pixelsPerUnit", 20f);
        SetFloat(serialized, "gapBelowHealthBar", 0.14f);
        SetInt(serialized, "sortingOrder", 105);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void PlaceDummies()
    {
        var dummyPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
        if (dummyPrefabGo == null)
            throw new Exception("[WeaponSetup] Prefab TargetDummy tidak bisa dimuat.");

        var scene = SceneManager.GetActiveScene();

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name.StartsWith("TargetDummy"))
                UnityEngine.Object.DestroyImmediate(root);
        }

        foreach (var position in DummyPositions)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(dummyPrefabGo);
            instance.transform.position = position;
        }
    }

    private static void ValidateInternal()
    {
        var problems = new List<string>();

        foreach (var name in Pivots.Keys)
        {
            string[] candidates =
            {
                WeaponFolder + "/" + name + ".png",
                ResourcesWeaponFolder + "/" + name + ".png"
            };
            string path = null;
            foreach (string candidate in candidates)
            {
                if (AssetDatabase.LoadAssetAtPath<Sprite>(candidate) != null)
                {
                    path = candidate;
                    break;
                }
            }

            if (path == null)
                problems.Add("Sprite senjata hilang: " + name);
            else if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.spritePixelsPerUnit != PixelsPerUnit)
                problems.Add("PPU sprite " + name + " bukan " + PixelsPerUnit);
        }

        var bulletPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/Bullet.prefab");
        if (bulletPrefab == null)
            problems.Add("Prefab Bullet tidak ditemukan.");
        else
        {
            if (bulletPrefab.GetComponent<Bullet>() == null) problems.Add("Prefab Bullet tanpa script Bullet.");
            if (bulletPrefab.GetComponent<Rigidbody2D>() == null) problems.Add("Prefab Bullet tanpa Rigidbody2D.");
            var bulletCollider = bulletPrefab.GetComponent<CircleCollider2D>();
            if (bulletCollider == null || !bulletCollider.isTrigger) problems.Add("Collider Bullet harus trigger.");
        }

        var dummyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/TargetDummy.prefab");
        if (dummyPrefab == null)
            problems.Add("Prefab TargetDummy tidak ditemukan.");
        else
        {
            if (dummyPrefab.GetComponent<TargetDummy>() == null) problems.Add("Prefab TargetDummy tanpa script.");
            if (dummyPrefab.GetComponent<BoxCollider2D>() == null) problems.Add("Prefab TargetDummy tanpa collider.");
        }

        var player = GameObject.Find("Player");
        if (player == null)
        {
            problems.Add("Player tidak ditemukan di scene.");
        }
        else
        {
            var pivot = player.transform.Find("WeaponPivot");
            if (pivot == null)
            {
                problems.Add("Player tanpa WeaponPivot.");
            }
            else
            {
                var pistol = pivot.Find("Pistol");
                if (pistol == null || pistol.GetComponent<SpriteRenderer>() == null)
                    problems.Add("WeaponPivot tanpa objek Pistol/SpriteRenderer.");

                var weapon = pivot.GetComponentInChildren<WeaponController>(true);
                if (weapon == null)
                {
                    problems.Add("Pistol tanpa WeaponController.");
                }
                else
                {
                    var serialized = new SerializedObject(weapon);
                    foreach (var field in new[] { "player", "weaponPivot", "weaponRenderer", "flashRenderer", "spriteSide", "spriteDiagUp", "spriteDiagDown", "bulletPrefab" })
                    {
                        if (serialized.FindProperty(field)?.objectReferenceValue == null)
                            problems.Add("WeaponController." + field + " belum di-assign.");
                    }

                    if (serialized.FindProperty("magazineSize")?.intValue != 6)
                        problems.Add("WeaponController.magazineSize harus 6.");

                    if (!Mathf.Approximately(serialized.FindProperty("reloadTime")?.floatValue ?? -1f, 1.5f))
                        problems.Add("WeaponController.reloadTime harus 1.5 detik.");
                }

                var hud = UnityEngine.Object.FindAnyObjectByType<AmmoHud>(FindObjectsInactive.Include);
                if (hud == null)
                {
                    problems.Add("Scene tanpa AmmoHud.");
                }
                else
                {
                    var hudSerialized = new SerializedObject(hud);
                    if (hudSerialized.FindProperty("weapon")?.objectReferenceValue == null)
                        problems.Add("AmmoHud.weapon belum di-assign.");

                    if (hud.transform.parent == null || hud.transform.parent.GetComponent<Camera>() == null)
                        problems.Add("AmmoHud harus jadi child kamera (HUD layar).");
                }

                var flash = pivot.Find("MuzzleFlash");
                if (flash == null || flash.GetComponent<SpriteRenderer>() == null)
                    problems.Add("WeaponPivot tanpa MuzzleFlash.");
            }
        }

        var scene = SceneManager.GetActiveScene();
        int dummyCount = scene.GetRootGameObjects().Count(go => go.name.StartsWith("TargetDummy"));
        if (dummyCount != DummyPositions.Length)
            problems.Add("Jumlah target dummy di scene = " + dummyCount + " (harus " + DummyPositions.Length + ").");

        if (problems.Count > 0)
        {
            foreach (var problem in problems)
                Debug.LogError("[WeaponSetup] " + problem);
            throw new Exception("[WeaponSetup] Validasi gagal: " + problems.Count + " masalah.");
        }
    }

    private static Sprite LoadSprite(string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(WeaponFolder + "/" + name + ".png");
        if (sprite == null)
            throw new Exception("[WeaponSetup] Sprite tidak ditemukan: " + name);
        return sprite;
    }

    private static void AssignReference(SerializedObject serialized, string propertyName, UnityEngine.Object value)
    {
        var property = serialized.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }

    private static void SetInt(SerializedObject serialized, string propertyName, int value)
    {
        var property = serialized.FindProperty(propertyName);
        if (property != null)
            property.intValue = value;
    }

    private static void SetFloat(SerializedObject serialized, string propertyName, float value)
    {
        var property = serialized.FindProperty(propertyName);
        if (property != null)
            property.floatValue = value;
    }

    private static void DeleteAssetSafe(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null)
            AssetDatabase.DeleteAsset(path);
    }
}
