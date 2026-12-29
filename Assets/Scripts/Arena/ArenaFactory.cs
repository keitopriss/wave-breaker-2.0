using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Membangun hierarki arena dari ArenaDefinition:
/// Grid > Floor/Walls (Tilemap + CompositeCollider2D), Props (Pillar_/Rock_),
/// SpawnPoints, dan ArenaManager.
///
/// Dipakai dua tempat dengan hasil layout yang sama persis:
/// - ArenaSetup (Editor): membuat prefab Assets/Resources/Arenas/ArenaN.prefab
///   dengan Tile asset permanen.
/// - BuildRuntime (fallback saat Play): membuat arena dari sprite di Resources
///   kalau prefab belum sempat dibuat.
/// </summary>
public static class ArenaFactory
{
    public const float PixelsPerUnit = 16f;

    public static GameObject Build(ArenaDefinition def, Tile[] floorTiles, Tile[] wallTiles,
        Sprite pillarSprite, Sprite rockSprite, Transform parent)
    {
        if (def == null) return null;

        var root = new GameObject("Arena");
        if (parent != null) root.transform.SetParent(parent, false);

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

        int width = Mathf.Max(1, Mathf.RoundToInt(def.Size.x));
        int height = Mathf.Max(1, Mathf.RoundToInt(def.Size.y));
        int minX = Mathf.RoundToInt(def.Center.x - width * 0.5f);
        int maxX = minX + width - 1;
        int minY = Mathf.RoundToInt(def.Center.y - height * 0.5f);
        int maxY = minY + height - 1;

        Color floorTint = def.FloorTint;
        Color wallTint = def.WallTint;
        bool hasFloor = floorTiles != null && floorTiles.Length > 0;
        bool hasWall = wallTiles != null && wallTiles.Length > 0;

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                int hash = unchecked((x * 73856093) ^ (y * 19349663)) & 0x7fffffff;
                var cell = new Vector3Int(x, y, 0);

                if (hasFloor)
                {
                    Tile floorTile = floorTiles[hash % floorTiles.Length];
                    if (floorTile != null)
                    {
                        floorMap.SetTile(cell, floorTile);
                        float tint = 0.93f + (hash % 8) * 0.01f;
                        floorMap.SetColor(cell, new Color(
                            tint * floorTint.r, tint * floorTint.g, tint * floorTint.b, floorTint.a));
                    }
                }

                bool border = x == minX || x == maxX || y == minY || y == maxY;
                if (border && hasWall)
                {
                    Tile wallTile = wallTiles[((x + y) & 1) % wallTiles.Length];
                    if (wallTile != null)
                    {
                        wallMap.SetTile(cell, wallTile);
                        wallMap.SetColor(cell, wallTint);
                    }
                }
            }
        }

        floorMap.CompressBounds();
        wallMap.CompressBounds();
        composite.GenerateGeometry();

        BuildProps(root.transform, def, pillarSprite, rockSprite);
        Transform[] spawns = BuildSpawnPoints(root.transform, def);
        BuildManager(root.transform, def, spawns);

        return root;
    }

    /// <summary>
    /// Fallback runtime: muat sprite dari Resources lalu buat Tile sementara.
    /// Dipakai kalau prefab belum ada (mis. sebelum menu Setup Arena dijalankan).
    /// </summary>
    public static GameObject BuildRuntime(ArenaDefinition def)
    {
        if (def == null) return null;

        var floorTiles = new Tile[ArenaCatalog.FloorTileCount];
        for (int i = 0; i < floorTiles.Length; i++)
        {
            Sprite sprite = LoadSprite(def, ArenaCatalog.FloorTileNames[i]);
            if (sprite != null) floorTiles[i] = CreateRuntimeTile(sprite, Tile.ColliderType.None);
        }

        var wallTiles = new Tile[ArenaCatalog.WallTileCount];
        for (int i = 0; i < wallTiles.Length; i++)
        {
            Sprite sprite = LoadSprite(def, ArenaCatalog.WallTileNames[i]);
            if (sprite != null) wallTiles[i] = CreateRuntimeTile(sprite, Tile.ColliderType.Grid);
        }

        Sprite pillar = LoadSprite(def, "pillar");
        Sprite rock = LoadSprite(def, "rock");

        if (floorTiles[0] == null || wallTiles[0] == null)
        {
            Debug.LogWarning("[ArenaFactory] Sprite arena '" + def.Id + "' tidak ditemukan di Resources/" +
                def.SpriteResourceFolder + ". Jalankan Tools > Wave Breaker > Setup Arena di Unity Editor.");
        }

        return Build(def, floorTiles, wallTiles, pillar, rock, null);
    }

    public static Sprite LoadSprite(ArenaDefinition def, string name)
    {
        if (def == null || string.IsNullOrEmpty(def.SpriteResourceFolder)) return null;
        return Resources.Load<Sprite>(def.SpriteResourceFolder + "/" + name);
    }

    private static Tile CreateRuntimeTile(Sprite sprite, Tile.ColliderType colliderType)
    {
        var tile = ScriptableObject.CreateInstance<Tile>();
        tile.sprite = sprite;
        tile.colliderType = colliderType;
        tile.color = Color.white;
        return tile;
    }

    private static void BuildProps(Transform parent, ArenaDefinition def, Sprite pillarSprite, Sprite rockSprite)
    {
        var props = new GameObject("Props");
        props.transform.SetParent(parent, false);

        for (int i = 0; i < def.PillarCount; i++)
        {
            CreateProp("Pillar_" + (i + 1), props.transform, def.PillarPosition(i),
                pillarSprite, new Vector2(1.8f, 1.7f), new Vector2(0f, -0.1f));
        }

        for (int i = 0; i < def.RockCount; i++)
        {
            CreateProp("Rock_" + (i + 1), props.transform, def.RockPosition(i),
                rockSprite, new Vector2(1.7f, 1.2f), new Vector2(0f, -0.1f));
        }
    }

    private static GameObject CreateProp(string name, Transform parent, Vector2 position,
        Sprite sprite, Vector2 colliderSize, Vector2 colliderOffset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(position.x, position.y, 0f);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = 0;

        var collider = go.AddComponent<BoxCollider2D>();
        collider.size = colliderSize;
        collider.offset = colliderOffset;

        return go;
    }

    private static Transform[] BuildSpawnPoints(Transform parent, ArenaDefinition def)
    {
        var group = new GameObject("SpawnPoints");
        group.transform.SetParent(parent, false);

        var points = new Transform[def.SpawnCount];
        for (int i = 0; i < points.Length; i++)
        {
            var go = new GameObject("SpawnPoint_" + (i + 1));
            go.transform.SetParent(group.transform, false);
            Vector2 position = def.SpawnPosition(i);
            go.transform.localPosition = new Vector3(position.x, position.y, 0f);
            points[i] = go.transform;
        }

        return points;
    }

    private static void BuildManager(Transform parent, ArenaDefinition def, Transform[] spawns)
    {
        var go = new GameObject("ArenaManager");
        go.transform.SetParent(parent, false);

        var manager = go.AddComponent<ArenaManager>();
        manager.Configure(def.Size, def.Center, spawns);
    }
}
