using UnityEngine;

/// <summary>
/// Sprite pixel prosedural untuk Ghost (musuh fase 4+ yang menghilang lalu
/// muncul di dekat player untuk menebas). Semua frame digambar dari pola
/// teks, jadi tidak butuh aset/import sprite.
/// </summary>
public static class GhostArt
{
    public const int Width = 24;
    public const int Height = 24;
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
        // Domain reload bisa dimatikan; build ulang sprite kalau "null palsu".
        if (walkA != null && walkB != null && attack != null &&
            flash != null && shadow != null && slash != null) return;

        walkA = BuildCreature(WalkAMask, "Ghost_WalkA", false);
        walkB = BuildCreature(WalkBMask, "Ghost_WalkB", false);
        attack = BuildCreature(AttackMask, "Ghost_Attack", false);
        flash = BuildCreature(WalkAMask, "Ghost_Flash", true);
        shadow = BuildSolid(ShadowMask, new Color32(0, 0, 0, 110), "Ghost_Shadow");
        slash = BuildSolid(SlashMask, new Color32(255, 232, 232, 235), "Ghost_Slash");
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
            case '#': return new Color32(14, 12, 20, 255);
            case 'r': return new Color32(34, 30, 46, 255);
            case 'R': return new Color32(58, 52, 76, 255);
            case 'k': return new Color32(92, 84, 112, 255);
            case 'd': return new Color32(52, 48, 66, 255);
            case 'e': return new Color32(236, 64, 64, 255);
            case 'E': return new Color32(255, 220, 210, 255);
            case 'g': return new Color32(128, 26, 34, 255);
            case 'w': return new Color32(196, 200, 214, 255);
            case 'W': return new Color32(238, 240, 248, 255);
            case 'h': return new Color32(118, 78, 46, 255);
            case 'H': return new Color32(160, 112, 64, 255);
            case 'b': return new Color32(196, 204, 222, 255);
            case 'B': return new Color32(245, 248, 255, 255);
            default: return PixelPalette.Clear;
        }
    }

    private static readonly string[] WalkAMask =
    {
        "........................",
        ".....###...#...#..###...",
        ".....#rr#.#r#.##.#rh#...",
        ".....#RR#.#r#.#r#rrh#...",
        ".....#Rkk#rrr#rrrrrh#...",
        ".....#Rkkkrrrrrrrrrh#...",
        "....#rRkkkrrrrrrrrrh#...",
        "....#rRkkkrdddrwrrrr#...",
        "....#RkkkkdggggwwwWW#...",
        "....#RkkkddddddwwwWW#...",
        "....#RkkdddddddwwwWW#...",
        "....#RkkdddddddddrWW#...",
        ".....#Rkddeeddeedrrr#...",
        ".....#RkddeeddeedrrB#...",
        "......#RkdddddddrrrhB#..",
        "......#RkkdddddrrrhhHB#.",
        "......#rRkrdddrrrrhh#B#.",
        ".......#RRRrrrrrr###.##.",
        ".......#rRRrrrrr#....##.",
        "........##RRrr###....##.",
        "..........#R##......##..",
        "...........#.......##...",
        "................####....",
        "................###.....",
    };

    private static readonly string[] WalkBMask =
    {
        "........................",
        ".....###...#...#.###....",
        ".....#rr#.#r#.##.#r#....",
        ".....#RR#.#r#.#r#rr#....",
        ".....#Rkk#rrr#rrrrr#....",
        ".....#Rkkkrrrrrrrrr#....",
        "....#rRkkkrrrrrrrrr#....",
        "....#rRkkkrdddrwrrr#....",
        "....#RkkkkdggggwwWW#....",
        "....#RkkkddddddwwWW#....",
        "....#RkkdddddddwwWW#....",
        "....#RkkdddddddddWW#....",
        ".....#Rkddeeddeedrr#....",
        ".....#Rkddeeddeedrr#....",
        "......#RkdddddddrrrB#...",
        "......#RkkdddddrrrhHB#..",
        "......#rRkrdddrrrrh#B#..",
        ".......#RRRrrrrrr##.##..",
        ".......#rRRrrrrr#...##..",
        "........##RRrr###...##..",
        "..........#R##.....##...",
        "...........#......##....",
        "...............####.....",
        "...............###......",
    };

    private static readonly string[] AttackMask =
    {
        "........................",
        ".....###...#...#..#.....",
        ".....#rr#.#r#.##.##.....",
        ".....#RR#.#r#.#r#r#.....",
        ".....#Rkk#rrr#rrrr#.....",
        ".....#Rkkkrrrrrrrr#.....",
        "....#rRkkkrrrrrrrr#.....",
        "....#rRkkkrdddrrrrr#....",
        "....#Rkkkkdggggwrrr#....",
        "....#Rkkkddddddwwrr#....",
        "....#Rkkddddddwwwww#....",
        "....#RkkddEEddwwWWW#.#..",
        ".....#RkddEEddEEWWW#.##.",
        ".....#RkddEEddEEWW#...##",
        "......#Rkdddddddrrr#...#",
        "......#Rkkdddddrrr#.....",
        "......#rRkrdddrrr#......",
        ".......#RRRrrrrrr#......",
        ".......#rRRrrrrr#.......",
        "........##RRrr###.......",
        "..........#R##.........#",
        "...........#..........##",
        ".....................##.",
        ".....................#..",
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
        "..........B.....",
        ".........b......",
        "........b.......",
        ".......b........",
        "......b.........",
        ".....b..........",
        "....b...........",
        "...b............",
        "...b............",
        "...b............",
        "....b...........",
        ".....b..........",
        "......b.........",
        ".......b........",
        "........b.......",
        ".........b......",
        "..........B.....",
    };
}
