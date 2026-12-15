using UnityEngine;

/// <summary>
/// Sprite pixel prosedural untuk Grave Crawler.
/// Semua frame digambar dari pola teks, jadi tidak butuh aset/import sprite.
/// Baris pertama pola adalah baris paling bawah (sesuai PixelSurface).
/// </summary>
public static class GraveCrawlerArt
{
    public const int Width = 22;
    public const int Height = 16;
    public const float PixelsPerUnit = 16f;

    private static Sprite walkA;
    private static Sprite walkB;
    private static Sprite attack;
    private static Sprite flash;
    private static Sprite shadow;
    private static Sprite slash;

    public static Sprite WalkA { get { Ensure(); return walkA; } }
    public static Sprite WalkB { get { Ensure(); return walkB; } }
    public static Sprite Attack { get { Ensure(); return attack; } }
    public static Sprite Flash { get { Ensure(); return flash; } }
    public static Sprite Shadow { get { Ensure(); return shadow; } }
    public static Sprite Slash { get { Ensure(); return slash; } }

    private static void Ensure()
    {
        // Saat Play Mode Options mematikan Domain Reload, sprite runtime bisa
        // menjadi "null palsu" di sesi berikutnya; build ulang kalau perlu.
        if (walkA != null && walkB != null && attack != null &&
            flash != null && shadow != null && slash != null) return;

        walkA = BuildCreature(WalkAMask, "GraveCrawler_WalkA", false);
        walkB = BuildCreature(WalkBMask, "GraveCrawler_WalkB", false);
        attack = BuildCreature(AttackMask, "GraveCrawler_Attack", false);
        flash = BuildCreature(WalkAMask, "GraveCrawler_Flash", true);
        shadow = BuildSolid(ShadowMask, new Color32(0, 0, 0, 110), "GraveCrawler_Shadow");
        slash = BuildSolid(SlashMask, new Color32(255, 248, 226, 235), "GraveCrawler_Slash");
    }

    private static Sprite BuildCreature(string[] mask, string name, bool solidWhite)
    {
        var surface = new PixelSurface(Width, Height);
        surface.Clear(PixelPalette.Clear);

        for (int row = 0; row < Height; row++)
        {
            string line = mask[row];
            for (int x = 0; x < Width && x < line.Length; x++)
            {
                char ch = line[x];
                if (ch == '.') continue;

                surface.Px(x, row, solidWhite ? new Color32(255, 255, 255, 255) : Palette(ch));
            }
        }

        return surface.ToSprite(PixelsPerUnit, name);
    }

    private static Sprite BuildSolid(string[] mask, Color32 color, string name)
    {
        int height = mask.Length;
        int width = mask[0].Length;

        var surface = new PixelSurface(width, height);
        surface.Clear(PixelPalette.Clear);

        for (int row = 0; row < height; row++)
        {
            string line = mask[row];
            for (int x = 0; x < width && x < line.Length; x++)
            {
                if (line[x] != '.') surface.Px(x, row, color);
            }
        }

        return surface.ToSprite(PixelsPerUnit, name);
    }

    private static Color32 Palette(char ch)
    {
        switch (ch)
        {
            case '#': return new Color32(22, 19, 26, 255);
            case 'd': return new Color32(92, 102, 88, 255);
            case 's': return new Color32(138, 150, 128, 255);
            case 'S': return new Color32(178, 190, 162, 255);
            case 'c': return new Color32(54, 48, 64, 255);
            case 'C': return new Color32(78, 70, 92, 255);
            case 'l': return new Color32(104, 94, 118, 255);
            case 'b': return new Color32(228, 224, 198, 255);
            case 'B': return new Color32(250, 248, 226, 255);
            case 'e': return new Color32(236, 72, 56, 255);
            case 'g': return new Color32(128, 28, 28, 255);
            case 'm': return new Color32(104, 30, 32, 255);
            default: return PixelPalette.Clear;
        }
    }

    private static readonly string[] WalkAMask =
    {
        ".....#..#.............",
        "....#d#ds#....#...#...",
        ".....#d#s....#d#.b..#.",
        "......d##....d#..#bb..",
        "......#s###.#d###Sbb#.",
        ".....##s#ddd##dmmmm#..",
        "....#cd#dCdddd#sb#s##.",
        "...Ccddddddddd#s#sss#.",
        "..##ssdddsssc#s#g#eg#.",
        "...csCCCCCssSs#ssS##..",
        "...cccccccccs######...",
        "...#ccccScc###........",
        "....#######...........",
        "......#..#............",
        "......................",
        "......................",
    };

    private static readonly string[] WalkBMask =
    {
        ".....#..#.............",
        "....#d#ds#....#...#...",
        ".....#d#s....#d#.b.##.",
        "......d##....d#..#b...",
        "......#s###.#d###Sbb#.",
        ".....##s#ddd##dmmmm#..",
        "....#cd#dCdddd#sb#s##.",
        "...Ccddddddddd#s#sss#.",
        "..##ssdddsssc#s#g#eg#.",
        "...csCCCCCssSs#ssS##..",
        "...cccccccccs######...",
        "...#ccccScc###........",
        "....#######...........",
        "......#..#............",
        "......................",
        "......................",
    };

    private static readonly string[] AttackMask =
    {
        ".....#..#.............",
        "....#d#ds#....#.......",
        ".....#d#s....#d#......",
        "......d##....d#.......",
        "......#s###.#d##d##...",
        ".....##s#ddd##ddmmm#..",
        "....#cd#dCddddssbsb##.",
        "...Ccdddddddd##sssss#.",
        "..##ssdddsss#sssg#egbB",
        "...csCCCCCssS####SssbB",
        "...cccccccccs#########",
        "...#ccccScc###........",
        "....#######...........",
        "......#..#............",
        "......................",
        "......................",
    };

    private static readonly string[] ShadowMask =
    {
        "..................",
        "..##############..",
        ".################.",
        ".################.",
        "..##############..",
        "..................",
    };

    private static readonly string[] SlashMask =
    {
        "........B.......",
        ".......b........",
        "......b.........",
        ".....b..........",
        "....b...........",
        "...b......B.....",
        "..b......B......",
        ".b......B.......",
        "b......b........",
        "......b.........",
        ".....b..........",
        "....b...........",
        "...b......B.....",
        "..b......B......",
        ".b......B.......",
        "b......b........",
    };
}
