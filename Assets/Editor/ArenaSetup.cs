using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Membuat prefab chapter arena (Arena 1 & Arena 2) dari ArenaCatalog.
/// Prefab disimpan di Assets/Resources/Arenas/ArenaN.prefab, lengkap dengan
/// Tilemap Floor/Walls + CompositeCollider2D, Props (Pillar_/Rock_),
/// SpawnPoints, dan ArenaManager. Satu scene gameplay (SampleScene) memilih
/// prefab ini saat Play lewat WaveBreakerBootstrap.
///
/// Jalankan manual : Tools > Wave Breaker > Setup Arena
/// Validasi        : Tools > Wave Breaker > Validate Arena
/// Auto-setup saat prefab belum ada (sekali per sesi Editor).
/// </summary>
public static class ArenaSetup
{
    private const string PrefabsFolder = "Assets/Resources/Arenas";
    private const string SpritesRoot = "Assets/Resources";
    private const float PixelsPerUnit = ArenaFactory.PixelsPerUnit;
    private const string SessionKey = "WaveBreaker.ArenaPrefabs.Checked";

    private static readonly string[] PropSpriteNames = { "pillar", "rock" };

    [InitializeOnLoadMethod]
    private static void QueueAutoSetup()
    {
        EditorApplication.delayCall += TryAutoSetup;
    }

    private static void TryAutoSetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryAutoSetup;
            return;
        }

        if (SessionState.GetBool(SessionKey, false) && AllPrefabsExist()) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        SessionState.SetBool(SessionKey, true);
        if (AllPrefabsExist()) return;

        Debug.Log("[ArenaSetup] Auto-setup: membuat prefab Arena 1 & Arena 2...");
        try
        {
            Run();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ArenaSetup] Auto-setup gagal: " + e.Message +
                " Jalankan manual: Tools > Wave Breaker > Setup Arena");
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.delayCall += TryAutoSetup;
    }

    [MenuItem("Tools/Wave Breaker/Setup Arena")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ArenaSetup] Keluar dari Play Mode dulu sebelum setup arena.");
            return;
        }

        try
        {
            BuildAll();
            SessionState.SetBool(SessionKey, true);
            Debug.Log("[ArenaSetup] Selesai: prefab arena siap (" + ArenaCatalog.Count + " arena).");
        }
        catch (Exception e)
        {
            Debug.LogError("[ArenaSetup] GAGAL: " + e);
            throw;
        }
    }

    [MenuItem("Tools/Wave Breaker/Validate Arena")]
    public static void Validate()
    {
        try
        {
            ValidatePrefabs();
            Debug.Log("[ArenaSetup] VALIDASI OK - semua prefab arena, tilemap, penghalang, spawn point, dan ArenaManager lengkap.");
        }
        catch (Exception e)
        {
            Debug.LogError("[ArenaSetup] VALIDASI GAGAL: " + e.Message);
            throw;
        }
    }

    // ------------------------------------------------------------------
    // Build
    // ------------------------------------------------------------------

    private static void BuildAll()
    {
        EnsureAssetFolder(PrefabsFolder);

        foreach (var def in ArenaCatalog.All)
            ConfigureSprites(def);

        AssetDatabase.Refresh();

        foreach (var def in ArenaCatalog.All)
            BuildPrefab(def);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        ValidatePrefabs();
    }

    private static void BuildPrefab(ArenaDefinition def)
    {
        EnsureAssetFolder(def.TileFolder);

        var floorTiles = GetOrCreateTiles(def, ArenaCatalog.FloorTileNames, Tile.ColliderType.None);
        var wallTiles = GetOrCreateTiles(def, ArenaCatalog.WallTileNames, Tile.ColliderType.Grid);
        Sprite pillarSprite = LoadResourceSprite(def, "pillar");
        Sprite rockSprite = LoadResourceSprite(def, "rock");

        GameObject root = ArenaFactory.Build(def, floorTiles, wallTiles, pillarSprite, rockSprite, null);
        string path = PrefabPath(def);

        try
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static bool AllPrefabsExist()
    {
        foreach (var def in ArenaCatalog.All)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(def)) == null) return false;
        }
        return true;
    }

    private static string PrefabPath(ArenaDefinition def)
    {
        return "Assets/Resources/" + def.PrefabResource + ".prefab";
    }

    private static string SpritePath(ArenaDefinition def, string name)
    {
        return SpritesRoot + "/" + def.SpriteResourceFolder + "/" + name + ".png";
    }

    private static void EnsureAssetFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;

        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static void ConfigureSprites(ArenaDefinition def)
    {
        EnsureAssetFolder(SpritesRoot + "/" + def.SpriteResourceFolder);

        var names = new List<string>();
        names.AddRange(ArenaCatalog.FloorTileNames);
        names.AddRange(ArenaCatalog.WallTileNames);
        names.AddRange(PropSpriteNames);

        foreach (string name in names)
        {
            string path = SpritePath(def, name);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new Exception("[ArenaSetup] Sprite tidak ditemukan / bukan texture: " + path);

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                Mathf.Abs(importer.spritePixelsPerUnit - PixelsPerUnit) > 0.001f ||
                importer.filterMode != FilterMode.Point ||
                importer.mipmapEnabled ||
                importer.wrapMode != TextureWrapMode.Clamp)
                changed = true;

            if (!changed) continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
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

    private static Tile[] GetOrCreateTiles(ArenaDefinition def, string[] names, Tile.ColliderType colliderType)
    {
        var tiles = new Tile[names.Length];

        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            string spritePath = SpritePath(def, name);
            string tilePath = def.TileFolder + "/" + name + ".asset";

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (sprite == null)
                throw new Exception("[ArenaSetup] Sprite tidak ditemukan: " + spritePath);

            var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, tilePath);
            }

            tile.sprite = sprite;
            tile.colliderType = colliderType;
            tile.color = Color.white;
            EditorUtility.SetDirty(tile);

            tiles[i] = tile;
        }

        AssetDatabase.SaveAssets();
        return tiles;
    }

    private static Sprite LoadResourceSprite(ArenaDefinition def, string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath(def, name));
        if (sprite == null)
            throw new Exception("[ArenaSetup] Sprite tidak ditemukan: " + SpritePath(def, name));
        return sprite;
    }

    // ------------------------------------------------------------------
    // Validasi prefab
    // ------------------------------------------------------------------

    private static void ValidatePrefabs()
    {
        var problems = new List<string>();

        foreach (var def in ArenaCatalog.All)
            ValidatePrefab(def, problems);

        if (problems.Count > 0)
        {
            foreach (var problem in problems)
                Debug.LogError("[ArenaSetup] " + problem);
            throw new Exception("[ArenaSetup] Validasi gagal: " + problems.Count + " masalah.");
        }
    }

    private static void ValidatePrefab(ArenaDefinition def, List<string> problems)
    {
        string path = PrefabPath(def);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            problems.Add("Prefab arena hilang: " + path);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        if (root == null)
        {
            problems.Add("Prefab tidak bisa dimuat: " + path);
            return;
        }

        try
        {
            string label = "[" + def.Id + "] ";
            int width = Mathf.Max(1, Mathf.RoundToInt(def.Size.x));
            int height = Mathf.Max(1, Mathf.RoundToInt(def.Size.y));

            var grid = root.transform.Find("Grid");
            if (grid == null || grid.GetComponent<Grid>() == null)
            {
                problems.Add(label + "Prefab tanpa Grid.");
                return;
            }

            var floor = grid.Find("Floor");
            Tilemap floorMap = floor != null ? floor.GetComponent<Tilemap>() : null;
            if (floorMap == null)
            {
                problems.Add(label + "Prefab tanpa Tilemap Floor.");
            }
            else
            {
                int count = CountTiles(floorMap);
                if (count != width * height)
                    problems.Add(label + "Tile lantai = " + count + " (harus " + (width * height) + ").");
            }

            var walls = grid.Find("Walls");
            if (walls == null)
            {
                problems.Add(label + "Prefab tanpa Tilemap Walls.");
            }
            else
            {
                var wallMap = walls.GetComponent<Tilemap>();
                if (wallMap == null)
                {
                    problems.Add(label + "Walls tanpa Tilemap.");
                }
                else
                {
                    int wallCount = CountTiles(wallMap);
                    int expectedWall = 2 * (width + height) - 4;
                    if (wallCount != expectedWall)
                        problems.Add(label + "Tile dinding = " + wallCount + " (harus " + expectedWall + ").");
                }

                var wallCollider = walls.GetComponent<TilemapCollider2D>();
                if (wallCollider == null || wallCollider.compositeOperation == Collider2D.CompositeOperation.None)
                    problems.Add(label + "Walls tanpa TilemapCollider2D (compositeOperation).");

                var composite = walls.GetComponent<CompositeCollider2D>();
                if (composite == null) problems.Add(label + "Walls tanpa CompositeCollider2D.");

                var body = walls.GetComponent<Rigidbody2D>();
                if (body == null || body.bodyType != RigidbodyType2D.Static)
                    problems.Add(label + "Walls tanpa Rigidbody2D Static.");
            }

            int pillars = 0;
            int rocks = 0;
            var propColliders = new List<Collider2D>();
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.StartsWith("Pillar_")) pillars++;
                else if (child.name.StartsWith("Rock_")) rocks++;

                if (child.name.StartsWith("Pillar_") || child.name.StartsWith("Rock_"))
                {
                    var col = child.GetComponent<Collider2D>();
                    if (col == null) problems.Add(label + child.name + " tanpa collider.");
                    else propColliders.Add(col);

                    if (child.GetComponent<SpriteRenderer>() == null)
                        problems.Add(label + child.name + " tanpa SpriteRenderer.");
                }
            }

            if (pillars != def.PillarCount)
                problems.Add(label + "Jumlah pilar = " + pillars + " (harus " + def.PillarCount + ").");
            if (rocks != def.RockCount)
                problems.Add(label + "Jumlah batu = " + rocks + " (harus " + def.RockCount + ").");

            var spawnGroup = root.transform.Find("SpawnPoints");
            int spawnCount = spawnGroup != null ? spawnGroup.childCount : 0;
            if (spawnGroup == null || spawnCount != def.SpawnCount)
                problems.Add(label + "SpawnPoints = " + spawnCount + " (harus " + def.SpawnCount + ").");

            var manager = root.GetComponentInChildren<ArenaManager>();
            if (manager == null)
            {
                problems.Add(label + "Prefab tanpa ArenaManager.");
            }
            else
            {
                if ((manager.Size - def.Size).sqrMagnitude > 0.01f)
                    problems.Add(label + "ArenaManager.Size tidak cocok dengan definisi.");
                if ((manager.Center - def.Center).sqrMagnitude > 0.01f)
                    problems.Add(label + "ArenaManager.Center tidak cocok dengan definisi.");
                if (manager.SpawnPoints == null || manager.SpawnPoints.Length != def.SpawnCount)
                    problems.Add(label + "ArenaManager.spawnPoints belum di-assign lengkap.");
            }

            if (spawnGroup != null)
            {
                foreach (Transform spawn in spawnGroup)
                {
                    Vector2 pos = spawn.position;
                    if (manager != null && !manager.Contains(pos, 0.01f))
                        problems.Add(label + spawn.name + " berada di luar arena: " + pos);

                    foreach (var prop in propColliders)
                    {
                        if (prop == null) continue;
                        Bounds b = prop.bounds;
                        if (pos.x >= b.min.x - 0.5f && pos.x <= b.max.x + 0.5f &&
                            pos.y >= b.min.y - 0.5f && pos.y <= b.max.y + 0.5f)
                        {
                            problems.Add(label + spawn.name + " terlalu dekat / di dalam " + prop.name + ".");
                            break;
                        }
                    }
                }
            }

            // Pastikan semua tile memakai sprite yang memang ter-assign.
            ValidateTilemapSprites(label + "Floor", floorMap, problems);
            ValidateTilemapSprites(label + "Walls", walls != null ? walls.GetComponent<Tilemap>() : null, problems);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ValidateTilemapSprites(string label, Tilemap map, List<string> problems)
    {
        if (map == null) return;

        foreach (var position in map.cellBounds.allPositionsWithin)
        {
            if (!map.HasTile(position)) continue;
            var tile = map.GetTile(position) as Tile;
            if (tile == null || tile.sprite == null)
            {
                problems.Add(label + " punya tile tanpa sprite di " + position + ".");
                return;
            }
        }
    }

    private static int CountTiles(Tilemap tilemap)
    {
        if (tilemap == null) return 0;

        int count = 0;
        foreach (var position in tilemap.cellBounds.allPositionsWithin)
        {
            if (tilemap.HasTile(position)) count++;
        }
        return count;
    }
}
