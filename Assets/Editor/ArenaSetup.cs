using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Setup arena wave bergaya 20 Minutes Till Dawn / Brotato.
/// Ukuran arena, posisi pilar/batu, dan spawn point dihitung dari ArenaWidth/ArenaHeight,
/// jadi cukup ubah dua konstanta itu untuk memperbesar/memperkecil arena.
///
/// Jalankan: Tools > Wave Breaker > Setup Arena
/// Batch   : -executeMethod ArenaSetup.Run
/// </summary>
public static class ArenaSetup
{
    private const string ArtFolder = "Assets/Art/Arena";
    private const string TileFolder = "Assets/Tiles/Arena";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const float PixelsPerUnit = 16f;

    private const int ArenaWidth = 50;
    private const int ArenaHeight = 28;

    private static readonly Vector2 ArenaSize = new Vector2(ArenaWidth, ArenaHeight);
    private static readonly Vector2 ArenaCenter = Vector2.zero;

    private static readonly int MinX = -ArenaWidth / 2;
    private static readonly int MaxX = MinX + ArenaWidth - 1;
    private static readonly int MinY = -ArenaHeight / 2;
    private static readonly int MaxY = MinY + ArenaHeight - 1;

    private static readonly string[] FloorNames = { "floor_00", "floor_01", "floor_02", "floor_03" };
    private static readonly string[] WallNames = { "wall_00", "wall_01" };

    // Posisi batu dalam fraksi setengah ukuran arena (x, y).
    private static readonly Vector2[] RockAnchors =
    {
        new Vector2(-0.80f, 0.64f), new Vector2(-0.36f, 0.64f),
        new Vector2(0.36f, 0.64f), new Vector2(0.80f, 0.64f),
        new Vector2(-0.80f, 0.21f), new Vector2(-0.36f, 0.21f),
        new Vector2(0.36f, 0.21f), new Vector2(0.80f, 0.21f),
        new Vector2(-0.80f, -0.21f), new Vector2(-0.36f, -0.21f),
        new Vector2(0.36f, -0.21f), new Vector2(0.80f, -0.21f),
        new Vector2(-0.80f, -0.64f), new Vector2(-0.36f, -0.64f),
        new Vector2(0.36f, -0.64f), new Vector2(0.80f, -0.64f)
    };

    // 6 titik per sisi (kiri/kanan/atas/bawah) = 24 spawn point.
    private static readonly float[] SpawnLineAnchors = { -0.80f, -0.48f, -0.16f, 0.16f, 0.48f, 0.80f };

    [MenuItem("Tools/Wave Breaker/Setup Arena")]
    public static void Run()
    {
        try
        {
            EnsureFolders();
            ConfigureSprites();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var floorTiles = GetOrCreateTiles(FloorNames, Tile.ColliderType.None);
            var wallTiles = GetOrCreateTiles(WallNames, Tile.ColliderType.Grid);

            BuildArena(floorTiles, wallTiles);
            SetupCamera();
            SetupPlayer();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ValidateInternal();

            Debug.Log("[ArenaSetup] Selesai: arena " + ArenaWidth + "x" + ArenaHeight
                + ", kamera follow, penghalang, dan spawn point siap.");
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
        if (SceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        ValidateInternal();
        Debug.Log("[ArenaSetup] VALIDASI OK - arena, kamera, penghalang, dan spawn point lengkap.");
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art"))
            AssetDatabase.CreateFolder("Assets", "Art");

        if (!AssetDatabase.IsValidFolder(ArtFolder))
            AssetDatabase.CreateFolder("Assets/Art", "Arena");

        if (!AssetDatabase.IsValidFolder("Assets/Tiles"))
            AssetDatabase.CreateFolder("Assets", "Tiles");

        if (!AssetDatabase.IsValidFolder(TileFolder))
            AssetDatabase.CreateFolder("Assets/Tiles", "Arena");
    }

    private static IEnumerable<string> AllSpriteNames()
    {
        foreach (var name in FloorNames) yield return name;
        foreach (var name in WallNames) yield return name;
        yield return "pillar";
        yield return "rock";
    }

    private static void ConfigureSprites()
    {
        AssetDatabase.Refresh();

        foreach (var name in AllSpriteNames())
        {
            string path = ArtFolder + "/" + name + ".png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new Exception("[ArenaSetup] Sprite tidak ditemukan / bukan texture: " + path);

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

        AssetDatabase.Refresh();
    }

    private static Tile[] GetOrCreateTiles(string[] names, Tile.ColliderType colliderType)
    {
        var tiles = new Tile[names.Length];

        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            string spritePath = ArtFolder + "/" + name + ".png";
            string tilePath = TileFolder + "/" + name + ".asset";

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

    private static void BuildArena(Tile[] floorTiles, Tile[] wallTiles)
    {
        var existing = GameObject.Find("Arena");
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing);

        var root = new GameObject("Arena");

        var gridGo = new GameObject("Grid");
        gridGo.transform.SetParent(root.transform, false);
        var grid = gridGo.AddComponent<Grid>();
        grid.cellSize = new Vector3(1f, 1f, 0f);
        grid.cellLayout = GridLayout.CellLayout.Rectangle;

        var floorGo = new GameObject("Floor");
        floorGo.transform.SetParent(gridGo.transform, false);
        var floorMap = floorGo.AddComponent<Tilemap>();
        var floorRenderer = floorGo.AddComponent<TilemapRenderer>();
        floorRenderer.sortingOrder = -20;

        var wallGo = new GameObject("Walls");
        wallGo.transform.SetParent(gridGo.transform, false);
        var wallMap = wallGo.AddComponent<Tilemap>();
        var wallRenderer = wallGo.AddComponent<TilemapRenderer>();
        wallRenderer.sortingOrder = -10;

        var wallCollider = wallGo.AddComponent<TilemapCollider2D>();
        var composite = wallGo.AddComponent<CompositeCollider2D>();
        var body = wallGo.GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Static;
        wallCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        composite.generationType = CompositeCollider2D.GenerationType.Synchronous;

        for (int x = MinX; x <= MaxX; x++)
        {
            for (int y = MinY; y <= MaxY; y++)
            {
                int hash = unchecked((x * 73856093) ^ (y * 19349663)) & 0x7fffffff;
                var cell = new Vector3Int(x, y, 0);

                floorMap.SetTile(cell, floorTiles[hash % floorTiles.Length]);

                float tint = 0.93f + (hash % 8) * 0.01f;
                floorMap.SetColor(cell, new Color(tint, tint, tint, 1f));

                bool border = x == MinX || x == MaxX || y == MinY || y == MaxY;
                if (border)
                    wallMap.SetTile(cell, wallTiles[(x + y) & 1]);
            }
        }

        floorMap.CompressBounds();
        wallMap.CompressBounds();
        composite.GenerateGeometry();

        BuildProps(root.transform);
        var spawns = BuildSpawnPoints(root.transform);
        BuildManager(root.transform, spawns);
    }

    private static Vector3[] BuildPillarPositions()
    {
        float x = ArenaSize.x * 0.5f - 11f;
        float y = ArenaSize.y * 0.5f - 6f;

        return new[]
        {
            new Vector3(-x, y, 0f),
            new Vector3(x, y, 0f),
            new Vector3(-x, -y, 0f),
            new Vector3(x, -y, 0f)
        };
    }

    private static Vector3[] BuildRockPositions()
    {
        var half = ArenaSize * 0.5f;
        var result = new Vector3[RockAnchors.Length];

        for (int i = 0; i < RockAnchors.Length; i++)
        {
            float jitterX = ((i * 37) % 11 - 5) * 0.12f;
            float jitterY = ((i * 53) % 9 - 4) * 0.12f;

            result[i] = new Vector3(
                RockAnchors[i].x * half.x + jitterX,
                RockAnchors[i].y * half.y + jitterY,
                0f);
        }

        return result;
    }

    private static void BuildProps(Transform parent)
    {
        var props = new GameObject("Props");
        props.transform.SetParent(parent, false);

        var pillarSprite = LoadSprite("pillar");
        var rockSprite = LoadSprite("rock");

        var pillars = BuildPillarPositions();
        for (int i = 0; i < pillars.Length; i++)
        {
            CreateProp("Pillar_" + (i + 1), props.transform, pillars[i],
                pillarSprite, new Vector2(1.8f, 1.7f), new Vector2(0f, -0.1f));
        }

        var rocks = BuildRockPositions();
        for (int i = 0; i < rocks.Length; i++)
        {
            CreateProp("Rock_" + (i + 1), props.transform, rocks[i],
                rockSprite, new Vector2(1.7f, 1.2f), new Vector2(0f, -0.1f));
        }
    }

    private static GameObject CreateProp(string name, Transform parent, Vector3 position,
        Sprite sprite, Vector2 colliderSize, Vector2 colliderOffset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = 0;

        var collider = go.AddComponent<BoxCollider2D>();
        collider.size = colliderSize;
        collider.offset = colliderOffset;

        return go;
    }

    private static Vector3[] BuildSpawnPositions()
    {
        var half = ArenaSize * 0.5f;
        float sideX = half.x - 2.5f;
        float sideY = half.y - 2.5f;

        var positions = new List<Vector3>(SpawnLineAnchors.Length * 4);

        foreach (var t in SpawnLineAnchors)
        {
            positions.Add(new Vector3(t * half.x, sideY, 0f));
            positions.Add(new Vector3(t * half.x, -sideY, 0f));
            positions.Add(new Vector3(-sideX, t * half.y, 0f));
            positions.Add(new Vector3(sideX, t * half.y, 0f));
        }

        return positions.ToArray();
    }

    private static Transform[] BuildSpawnPoints(Transform parent)
    {
        var group = new GameObject("SpawnPoints");
        group.transform.SetParent(parent, false);

        var positions = BuildSpawnPositions();
        var points = new Transform[positions.Length];

        for (int i = 0; i < positions.Length; i++)
        {
            var go = new GameObject("SpawnPoint_" + (i + 1));
            go.transform.SetParent(group.transform, false);
            go.transform.position = positions[i];
            points[i] = go.transform;
        }

        return points;
    }

    private static void BuildManager(Transform parent, Transform[] spawns)
    {
        var go = new GameObject("ArenaManager");
        go.transform.SetParent(parent, false);

        var manager = go.AddComponent<ArenaManager>();
        var serialized = new SerializedObject(manager);
        serialized.FindProperty("arenaSize").vector2Value = ArenaSize;
        serialized.FindProperty("arenaCenter").vector2Value = ArenaCenter;

        var array = serialized.FindProperty("spawnPoints");
        array.arraySize = spawns.Length;
        for (int i = 0; i < spawns.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetupCamera()
    {
        var cam = Camera.main;
        if (cam == null)
            throw new Exception("[ArenaSetup] Main Camera tidak ditemukan.");

        var follow = cam.GetComponent<CameraFollow>();
        if (follow != null)
            follow.enabled = false;

        var arenaCamera = cam.GetComponent<ArenaCamera>();
        if (arenaCamera == null)
            arenaCamera = cam.gameObject.AddComponent<ArenaCamera>();

        var player = GameObject.Find("Player");
        if (player == null)
            throw new Exception("[ArenaSetup] Player tidak ditemukan.");

        var serialized = new SerializedObject(arenaCamera);
        serialized.FindProperty("mode").enumValueIndex = (int)ArenaCamera.Mode.FollowPlayer;
        serialized.FindProperty("arenaSize").vector2Value = ArenaSize;
        serialized.FindProperty("arenaCenter").vector2Value = ArenaCenter;
        serialized.FindProperty("followTarget").objectReferenceValue = player.transform;
        serialized.FindProperty("followSmoothTime").floatValue = 0.12f;
        serialized.FindProperty("followZoom").floatValue = 6f;
        serialized.FindProperty("clampToArena").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(20, 16, 31, 255);
        cam.transform.position = new Vector3(ArenaCenter.x, ArenaCenter.y, -10f);
    }

    private static void SetupPlayer()
    {
        var player = GameObject.Find("Player");
        if (player == null)
            throw new Exception("[ArenaSetup] Player tidak ditemukan di scene.");

        player.transform.position = Vector3.zero;
    }

    private static void ValidateInternal()
    {
        var problems = new List<string>();

        foreach (var name in AllSpriteNames())
        {
            string spritePath = ArtFolder + "/" + name + ".png";
            if (AssetDatabase.LoadAssetAtPath<Sprite>(spritePath) == null)
                problems.Add("Sprite arena hilang: " + name);

            if (AssetImporter.GetAtPath(spritePath) is TextureImporter importer
                && importer.spritePixelsPerUnit != PixelsPerUnit)
                problems.Add("PPU " + name + " bukan " + PixelsPerUnit);
        }

        foreach (var name in FloorNames)
        {
            if (AssetDatabase.LoadAssetAtPath<Tile>(TileFolder + "/" + name + ".asset") == null)
                problems.Add("Tile asset hilang: " + name);
        }

        foreach (var name in WallNames)
        {
            if (AssetDatabase.LoadAssetAtPath<Tile>(TileFolder + "/" + name + ".asset") == null)
                problems.Add("Tile asset hilang: " + name);
        }

        var arena = GameObject.Find("Arena");
        if (arena == null)
        {
            problems.Add("GameObject 'Arena' tidak ditemukan.");
        }
        else
        {
            var grid = arena.transform.Find("Grid");
            if (grid == null)
            {
                problems.Add("Arena tanpa Grid.");
            }
            else
            {
                var floor = grid.Find("Floor");
                if (floor == null || floor.GetComponent<Tilemap>() == null)
                {
                    problems.Add("Arena tanpa Tilemap Floor.");
                }
                else
                {
                    int floorCount = CountTiles(floor.GetComponent<Tilemap>());
                    int expectedFloor = ArenaWidth * ArenaHeight;
                    if (floorCount != expectedFloor)
                        problems.Add("Tile lantai = " + floorCount + " (harus " + expectedFloor + ").");
                }

                var walls = grid.Find("Walls");
                if (walls == null)
                {
                    problems.Add("Arena tanpa Tilemap Walls.");
                }
                else
                {
                    var wallMap = walls.GetComponent<Tilemap>();
                    if (wallMap == null)
                    {
                        problems.Add("Walls tanpa Tilemap.");
                    }
                    else
                    {
                        int wallCount = CountTiles(wallMap);
                        int expectedWall = 2 * (ArenaWidth + ArenaHeight) - 4;
                        if (wallCount != expectedWall)
                            problems.Add("Tile dinding = " + wallCount + " (harus " + expectedWall + ").");
                    }

                    var wallCollider = walls.GetComponent<TilemapCollider2D>();
                    if (wallCollider == null || wallCollider.compositeOperation == Collider2D.CompositeOperation.None)
                        problems.Add("Walls tanpa TilemapCollider2D (compositeOperation).");

                    var composite = walls.GetComponent<CompositeCollider2D>();
                    if (composite == null)
                        problems.Add("Walls tanpa CompositeCollider2D.");

                    var body = walls.GetComponent<Rigidbody2D>();
                    if (body == null || body.bodyType != RigidbodyType2D.Static)
                        problems.Add("Walls tanpa Rigidbody2D Static.");
                }
            }

            int pillars = 0;
            int rocks = 0;
            foreach (var child in arena.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.StartsWith("Pillar_")) pillars++;
                else if (child.name.StartsWith("Rock_")) rocks++;
            }

            int expectedPillars = BuildPillarPositions().Length;
            int expectedRocks = BuildRockPositions().Length;

            if (pillars != expectedPillars)
                problems.Add("Jumlah pilar = " + pillars + " (harus " + expectedPillars + ").");

            if (rocks != expectedRocks)
                problems.Add("Jumlah batu = " + rocks + " (harus " + expectedRocks + ").");

            var spawnGroup = arena.transform.Find("SpawnPoints");
            int expectedSpawns = BuildSpawnPositions().Length;
            if (spawnGroup == null || spawnGroup.childCount != expectedSpawns)
                problems.Add("SpawnPoints = " + (spawnGroup != null ? spawnGroup.childCount : 0)
                    + " (harus " + expectedSpawns + ").");

            var manager = arena.GetComponentInChildren<ArenaManager>();
            if (manager == null)
            {
                problems.Add("Arena tanpa ArenaManager.");
            }
            else
            {
                var serialized = new SerializedObject(manager);
                var array = serialized.FindProperty("spawnPoints");
                if (array == null || array.arraySize != expectedSpawns)
                    problems.Add("ArenaManager.spawnPoints belum di-assign lengkap.");
            }
        }

        var cam = Camera.main;
        if (cam == null)
        {
            problems.Add("Main Camera tidak ditemukan.");
        }
        else
        {
            var arenaCamera = cam.GetComponent<ArenaCamera>();
            if (arenaCamera == null)
            {
                problems.Add("Camera tanpa ArenaCamera.");
            }
            else
            {
                var serialized = new SerializedObject(arenaCamera);
                if (serialized.FindProperty("mode").enumValueIndex != (int)ArenaCamera.Mode.FollowPlayer)
                    problems.Add("ArenaCamera bukan mode FollowPlayer.");

                if (serialized.FindProperty("followTarget").objectReferenceValue == null)
                    problems.Add("ArenaCamera.followTarget belum di-assign.");

                if (Mathf.Abs(serialized.FindProperty("followZoom").floatValue - 6f) > 0.01f)
                    problems.Add("ArenaCamera.followZoom bukan 6.");

                if (!serialized.FindProperty("clampToArena").boolValue)
                    problems.Add("ArenaCamera.clampToArena harus aktif.");
            }

            var follow = cam.GetComponent<CameraFollow>();
            if (follow != null && follow.enabled)
                problems.Add("CameraFollow masih aktif (harus nonaktif untuk arena).");

            if (!cam.orthographic)
                problems.Add("Kamera arena harus orthographic.");

            if (Mathf.Abs(cam.transform.position.z + 10f) > 0.01f)
                problems.Add("Posisi z kamera bukan -10.");
        }

        var player = GameObject.Find("Player");
        if (player == null)
        {
            problems.Add("Player tidak ditemukan.");
        }
        else
        {
            var position = player.transform.position;
            float limitX = ArenaSize.x * 0.5f - 1.5f;
            float limitY = ArenaSize.y * 0.5f - 1.5f;
            if (Mathf.Abs(position.x) > limitX || Mathf.Abs(position.y) > limitY)
                problems.Add("Player berada di luar area main: " + position);
        }

        if (problems.Count > 0)
        {
            foreach (var problem in problems)
                Debug.LogError("[ArenaSetup] " + problem);
            throw new Exception("[ArenaSetup] Validasi gagal: " + problems.Count + " masalah.");
        }
    }

    private static Sprite LoadSprite(string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "/" + name + ".png");
        if (sprite == null)
            throw new Exception("[ArenaSetup] Sprite tidak ditemukan: " + name);
        return sprite;
    }

    private static int CountTiles(Tilemap tilemap)
    {
        if (tilemap == null) return 0;

        int count = 0;
        foreach (var position in tilemap.cellBounds.allPositionsWithin)
        {
            if (tilemap.HasTile(position))
                count++;
        }
        return count;
    }
}
