using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Definisi satu chapter arena: identitas, prefab, layout (ukuran, pilar,
/// batu, spawn point), tema visual, dan pengali kesulitan.
/// Semua arena memakai satu scene gameplay; bootstrap memilih definisi
/// berdasarkan pilihan di menu lalu meng-instansiasi prefabnya.
/// Menambah Arena 3 cukup menambah satu entri di ArenaCatalog.CreateAll().
/// </summary>
[Serializable]
public sealed class ArenaDefinition
{
    // --- Identitas & unlock ---
    public int Index;
    public string Id;
    public string DisplayName;
    public string ThemeName;
    public string[] InfoLines;

    // --- Aset (path relatif di Resources, tanpa ekstensi) ---
    public string PrefabResource;
    public string SpriteResourceFolder;
    public string TileFolder;

    // --- Arena & kamera ---
    public Vector2 Size;
    public Vector2 Center;
    public float CameraZoom;
    public Color32 BackgroundColor;
    public Color32 FloorTint = new Color32(255, 255, 255, 255);
    public Color32 WallTint = new Color32(255, 255, 255, 255);

    // --- Layout (koordinat relatif terhadap Center) ---
    public Vector2[] Pillars = new Vector2[0];
    public Vector2[] Rocks = new Vector2[0];
    public Vector2[] Spawns = new Vector2[0];

    // --- Pengali kesulitan ---
    public int EnemyAliveBonus;
    public int InitialBurstBonus;
    public float SpawnIntervalMultiplier = 1f;
    public float HexChanceMultiplier = 1f;
    public int HexMaxAliveBonus;
    public float LemgoIntervalMultiplier = 1f;
    public float GhostIntervalMultiplier = 1f;

    public int PillarCount => Pillars != null ? Pillars.Length : 0;
    public int RockCount => Rocks != null ? Rocks.Length : 0;
    public int SpawnCount => Spawns != null ? Spawns.Length : 0;

    public Vector2 PillarPosition(int i) => Center + Pillars[i];
    public Vector2 RockPosition(int i) => Center + Rocks[i];
    public Vector2 SpawnPosition(int i) => Center + Spawns[i];
}

/// <summary>
/// Katalog semua chapter arena. Urutan Index menentukan urutan unlock:
/// Arena 0 selalu terbuka; Arena i terbuka permanen setelah Arena i-1 ditamatkan.
/// </summary>
public static class ArenaCatalog
{
    public const int FloorTileCount = 4;
    public const int WallTileCount = 2;

    public static readonly string[] FloorTileNames = { "floor_00", "floor_01", "floor_02", "floor_03" };
    public static readonly string[] WallTileNames = { "wall_00", "wall_01" };

    private static ArenaDefinition[] all;
    private static ArenaDefinition active;

    public static ArenaDefinition[] All
    {
        get
        {
            if (all == null) all = CreateAll();
            return all;
        }
    }

    public static int Count => All.Length;

    /// <summary>Arena yang sedang dimainkan pada run ini.</summary>
    public static ArenaDefinition Active
    {
        get
        {
            if (active == null)
            {
                int index = LoadoutSelection.ArenaIndex;
                if (!PlayerUnlocks.IsArenaUnlocked(index)) index = 0;
                active = Get(index);
            }
            return active;
        }
        set { active = value; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActive()
    {
        active = null;
    }

    public static ArenaDefinition Get(int index)
    {
        var list = All;
        if (list.Length == 0) return null;
        return list[Mathf.Clamp(index, 0, list.Length - 1)];
    }

    /// <summary>Pilihan arena yang valid & terbuka; fallback ke Arena 1 kalau terkunci.</summary>
    public static ArenaDefinition GetUnlockedOrDefault(int index)
    {
        var def = Get(index);
        if (def == null) return null;
        if (!PlayerUnlocks.IsArenaUnlocked(def.Index))
        {
            def = Get(0);
            LoadoutSelection.ArenaIndex = def.Index;
        }
        return def;
    }

    public static bool TryGetNext(ArenaDefinition current, out ArenaDefinition next)
    {
        next = null;
        if (current == null) return false;

        var list = All;
        int nextIndex = current.Index + 1;
        if (nextIndex < 0 || nextIndex >= list.Length) return false;

        next = list[nextIndex];
        return next != null;
    }

    private static ArenaDefinition[] CreateAll()
    {
        var list = new List<ArenaDefinition>(2);
        list.Add(CreateArena1());
        list.Add(CreateArena2());
        return list.ToArray();
    }

    // ------------------------------------------------------------------
    // Arena 1 - Reruntuhan Senja (layout sama dengan arena awal)
    // ------------------------------------------------------------------
    private static ArenaDefinition CreateArena1()
    {
        var half = new Vector2(25f, 14f);

        return new ArenaDefinition
        {
            Index = 0,
            Id = "arena_1",
            DisplayName = "ARENA 1",
            ThemeName = "RERUNTUHAN SENJA",
            InfoLines = new[]
            {
                "RERUNTUHAN SENJA",
                "UKURAN 50 X 28",
                "TEMPAT AWAL PETUALANGAN"
            },
            PrefabResource = "Arenas/Arena1",
            SpriteResourceFolder = "Arena",
            TileFolder = "Assets/Tiles/Arena",
            Size = new Vector2(50f, 28f),
            Center = Vector2.zero,
            CameraZoom = 6f,
            BackgroundColor = new Color32(20, 16, 31, 255),
            Pillars = new[]
            {
                new Vector2(-14f, 8f), new Vector2(14f, 8f),
                new Vector2(-14f, -8f), new Vector2(14f, -8f)
            },
            Rocks = BuildRocks(
                new[]
                {
                    new Vector2(-0.80f, 0.64f), new Vector2(-0.36f, 0.64f),
                    new Vector2(0.36f, 0.64f), new Vector2(0.80f, 0.64f),
                    new Vector2(-0.80f, 0.21f), new Vector2(-0.36f, 0.21f),
                    new Vector2(0.36f, 0.21f), new Vector2(0.80f, 0.21f),
                    new Vector2(-0.80f, -0.21f), new Vector2(-0.36f, -0.21f),
                    new Vector2(0.36f, -0.21f), new Vector2(0.80f, -0.21f),
                    new Vector2(-0.80f, -0.64f), new Vector2(-0.36f, -0.64f),
                    new Vector2(0.36f, -0.64f), new Vector2(0.80f, -0.64f)
                }, half),
            Spawns = BuildSpawns(
                new[] { -0.80f, -0.48f, -0.16f, 0.16f, 0.48f, 0.80f },
                half, 2.5f, 2.5f),
            EnemyAliveBonus = 0,
            InitialBurstBonus = 0,
            SpawnIntervalMultiplier = 1f,
            HexChanceMultiplier = 1f,
            HexMaxAliveBonus = 0,
            LemgoIntervalMultiplier = 1f,
            GhostIntervalMultiplier = 1f
        };
    }

    // ------------------------------------------------------------------
    // Arena 2 - Gurun Merah (lebih sempit, lebih banyak penghalang & musuh)
    // ------------------------------------------------------------------
    private static ArenaDefinition CreateArena2()
    {
        var half = new Vector2(21f, 12f);

        return new ArenaDefinition
        {
            Index = 1,
            Id = "arena_2",
            DisplayName = "ARENA 2",
            ThemeName = "GURUN MERAH",
            InfoLines = new[]
            {
                "GURUN MERAH",
                "UKURAN 42 X 24 - LEBIH SEMPIT",
                "MUSUH +1, SPAWN LEBIH CEPAT",
                "PENYIHIR, RAKSASA, HANTU LEBIH SERING"
            },
            PrefabResource = "Arenas/Arena2",
            SpriteResourceFolder = "Arena2",
            TileFolder = "Assets/Tiles/Arena2",
            Size = new Vector2(42f, 24f),
            Center = Vector2.zero,
            CameraZoom = 5.7f,
            BackgroundColor = new Color32(30, 20, 14, 255),
            Pillars = new[]
            {
                new Vector2(-12f, 4f), new Vector2(12f, 4f),
                new Vector2(-12f, -4f), new Vector2(12f, -4f),
                new Vector2(0f, 7f), new Vector2(0f, -7f)
            },
            Rocks = new[]
            {
                new Vector2(-16f, 6.5f), new Vector2(16f, 6.5f),
                new Vector2(-16f, -6.5f), new Vector2(16f, -6.5f),
                new Vector2(-6f, 2.2f), new Vector2(6f, 2.2f),
                new Vector2(-6f, -2.2f), new Vector2(6f, -2.2f),
                new Vector2(-14f, 0f), new Vector2(14f, 0f),
                new Vector2(-3.5f, 8.2f), new Vector2(3.5f, 8.2f),
                new Vector2(-3.5f, -8.2f), new Vector2(3.5f, -8.2f)
            },
            Spawns = BuildSpawns(
                new[] { -0.78f, -0.40f, 0f, 0.40f, 0.78f },
                half, 2.6f, 2.4f),
            EnemyAliveBonus = 1,
            InitialBurstBonus = 1,
            SpawnIntervalMultiplier = 0.84f,
            HexChanceMultiplier = 1.3f,
            HexMaxAliveBonus = 1,
            LemgoIntervalMultiplier = 0.8f,
            GhostIntervalMultiplier = 0.78f
        };
    }

    /// <summary>Posisi batu dari anchor fraksi setengah arena + jitter deterministik.</summary>
    private static Vector2[] BuildRocks(Vector2[] anchors, Vector2 half)
    {
        var result = new Vector2[anchors.Length];
        for (int i = 0; i < anchors.Length; i++)
        {
            float jitterX = ((i * 37) % 11 - 5) * 0.12f;
            float jitterY = ((i * 53) % 9 - 4) * 0.12f;
            result[i] = new Vector2(
                anchors[i].x * half.x + jitterX,
                anchors[i].y * half.y + jitterY);
        }
        return result;
    }

    /// <summary>4 sisi x sejumlah anchor, digeser ke dalam sejauh inset dari dinding.</summary>
    private static Vector2[] BuildSpawns(float[] anchors, Vector2 half, float insetX, float insetY)
    {
        float sideX = half.x - insetX;
        float sideY = half.y - insetY;
        var list = new List<Vector2>(anchors.Length * 4);

        foreach (float t in anchors)
        {
            list.Add(new Vector2(t * half.x, sideY));
            list.Add(new Vector2(t * half.x, -sideY));
            list.Add(new Vector2(-sideX, t * half.y));
            list.Add(new Vector2(sideX, t * half.y));
        }

        return list.ToArray();
    }
}
