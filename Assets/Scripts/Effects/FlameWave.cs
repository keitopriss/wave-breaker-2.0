using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gelombang api dari skill Scarlett: bulan sabit api yang melaju lurus ke
/// arah bidik, menembus semua musuh (tiap musuh hanya kena sekali), membakar
/// yang tersentuh (BurnStatus: 3 damage/detik selama 3 detik), lalu padam
/// setelah jarak maksimum atau saat menabrak batu/pilar/dinding.
/// Sprite dua frame dibuat procedural (PixelSurface), tanpa aset tambahan.
/// </summary>
public class FlameWave : MonoBehaviour
{
    private const float Speed = 10.5f;
    private const float MaxDistance = 9f;
    private const float HitRadius = 0.62f;
    private const float HitForwardOffset = 0.28f;
    private const float SpawnForwardOffset = 0.2f;
    private const float FrameTime = 0.07f;
    private const float PixelsPerUnit = 16f;
    private const int SortingOrder = 6;

    private const int FrameWidth = 28;
    private const int FrameHeight = 24;

    // Dua frame bulan sabit api (baris atas dulu). Badan api di kanan
    // (depan), lidah api kecil tertinggal di kiri.
    private static readonly string[][] Frames =
    {
        new[]
        {
            "................##..........",
            "...............#rr####......",
            "...........####ywWwyor#.....",
            "..........#ror###owWwyo#....",
            ".........#rror#..#ryWWyo#...",
            "........#ryyr#....#ryWWyo#..",
            ".........#rrr#.....#oyWWyr#.",
            "..........###.......#owWwor#",
            "....................#ryWWyr#",
            ".........##.........#rywWwo#",
            "........#oo#........#rowWwo#",
            "........#oo#.........#owWwor",
            ".........##..........#owWwor",
            "....................#rowWwo#",
            "....................#rywWwo#",
            "....................#ryWWyr#",
            ".........###........#owWwor#",
            "........#rrr#......#oyWWyr#.",
            "........#ryy##....#ryWWyo#..",
            "........#ryyrr#..#ryWWyo#...",
            "........#rrror###owWwyo#....",
            ".........##rr##ywWwyor#.....",
            "...........##..#rr####......",
            "................##.........."
        },
        new[]
        {
            "................##..........",
            "...............#rr####......",
            "..............#ywWwyor#.....",
            "...........###.##owWwyo#....",
            "..........#ror#..#ryWWyo#...",
            ".........#rror#...#ryWWyo#..",
            "........#ryyr#.....#oyWWyr#.",
            ".........#yyr#......#owWwor#",
            "..........###.......#ryWWyr#",
            "....................#rywWwo#",
            "....................#rowWwo#",
            ".........##.........#owWwor.",
            "........#oo#.........#owWwor",
            "........#oo#........#rowWwo#",
            ".........##.........#rywWwo#",
            ".........###........#ryWWyr#",
            "........#rrr#.......#owWwor#",
            "........#ryy##.....#oyWWyr#.",
            "........#ryyrr#...#ryWWyo#..",
            "........#rrror#..#ryWWyo#...",
            ".........##rr#.##owWwyo#....",
            "...........##.#ywWwyor#.....",
            "...............#rr####......",
            "................##.........."
        }
    };

    private static readonly Color32 EmberColor = new Color32(130, 34, 22, 255);
    private static readonly Color32 RedOrangeColor = new Color32(208, 74, 30, 255);
    private static readonly Color32 OrangeColor = new Color32(244, 134, 40, 255);
    private static readonly Color32 YellowColor = new Color32(255, 190, 72, 255);
    private static readonly Color32 CoreColor = new Color32(255, 242, 178, 255);
    private static readonly Color32 WhiteCoreColor = new Color32(255, 255, 240, 255);

    private static readonly List<Sprite> cachedFrames = new List<Sprite>();

    private readonly HashSet<IBurnable> ignited = new HashSet<IBurnable>();
    private Vector2 direction;
    private float travelled;
    private float age;
    private SpriteRenderer spriteRenderer;
    private ArenaManager arena;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Domain reload bisa dimatikan; sprite procedural dibuat ulang.
        cachedFrames.Clear();
    }

    /// <summary>Lontarkan gelombang api dari posisi moncong ke arah bidik.</summary>
    public static FlameWave Spawn(Vector2 origin, Vector2 aim)
    {
        GameAudio.Play("flame_wave");

        Vector2 dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;

        var go = new GameObject("FlameWave");
        go.transform.position = origin + dir * SpawnForwardOffset;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

        var wave = go.AddComponent<FlameWave>();
        wave.direction = dir;
        return wave;
    }

    private void Awake()
    {
        spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = FrameSprite(0);
        spriteRenderer.sortingOrder = SortingOrder;

        arena = FindAnyObjectByType<ArenaManager>();
    }

    private void Update()
    {
        // Time.deltaTime == 0 saat jeda: gelombang ikut berhenti.
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        age += dt;
        float step = Speed * dt;
        travelled += step;
        transform.position += (Vector3)(direction * step);

        int frame = Mathf.FloorToInt(age / FrameTime) & 1;
        spriteRenderer.sprite = FrameSprite(frame);

        // Pusat tumbukan sedikit di depan pusat sprite (badan bulan sabit).
        Vector2 hitCenter = (Vector2)transform.position + direction * HitForwardOffset;
        if (CheckHits(hitCenter))
        {
            Destroy(gameObject);
            return;
        }

        if (travelled >= MaxDistance)
        {
            Destroy(gameObject);
            return;
        }

        if (arena != null && !arena.Contains((Vector2)transform.position, 0.5f))
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Bakar semua musuh di radius tumbukan (sekali per musuh) dan lanjut
    /// menembus. True kalau kena bidang padat (batu/pilar/dinding) → padam.
    /// </summary>
    private bool CheckHits(Vector2 center)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, HitRadius);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D hit = hits[i];
            if (hit == null || hit.isTrigger) continue;
            if (hit.GetComponentInParent<PlayerHealth>() != null) continue;
            if (hit.GetComponentInParent<PlayerMovement>() != null) continue;

            IBurnable burnable = hit.GetComponentInParent<IBurnable>();
            if (burnable != null)
            {
                if (burnable.IsAlive && ignited.Add(burnable))
                    BurnStatus.Ignite(burnable);
                continue;
            }

            // Selain musuh: batu, pilar, atau dinding → gelombang padam.
            return true;
        }

        return false;
    }

    /// <summary>Sprite frame api procedural, dibuat sekali per frame per sesi Play.</summary>
    private static Sprite FrameSprite(int index)
    {
        while (cachedFrames.Count <= index) cachedFrames.Add(null);

        Sprite cached = cachedFrames[index];
        if (cached != null) return cached;

        string[] mask = Frames[index];
        var surface = new PixelSurface(FrameWidth, FrameHeight);

        for (int row = 0; row < FrameHeight; row++)
        {
            string line = mask[row];
            int y = FrameHeight - 1 - row;

            // Pengaman: baris mask yang lebih pendek tidak boleh membuat
            // IndexOutOfRangeException; sisa piksel dianggap transparan.
            int lineWidth = Mathf.Min(FrameWidth, line.Length);
            for (int x = 0; x < lineWidth; x++)
            {
                Color32 color;
                if (!TryWaveColor(line[x], out color)) continue;
                surface.Px(x, y, color);
            }
        }

        cached = surface.ToSprite(PixelsPerUnit, "FlameWaveSprite" + index);
        cachedFrames[index] = cached;
        return cached;
    }

    private static bool TryWaveColor(char cell, out Color32 color)
    {
        switch (cell)
        {
            case '#': color = EmberColor; return true;
            case 'r': color = RedOrangeColor; return true;
            case 'o': color = OrangeColor; return true;
            case 'y': color = YellowColor; return true;
            case 'w': color = CoreColor; return true;
            case 'W': color = WhiteCoreColor; return true;
            default: color = default; return false;
        }
    }
}
