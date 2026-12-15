using UnityEngine;

/// <summary>
/// Sprite pixel prosedural untuk Lemgo (musuh tank besar fase 3+).
/// Semua frame digambar dari pola teks, jadi tidak butuh aset/import sprite.
/// Baris pertama pola adalah baris paling bawah (sesuai PixelSurface).
/// </summary>
public static class LemgoArt
{
    public const int Width = 30;
    public const int Height = 22;
    public const int ShadowWidth = 18;
    public const int ShadowHeight = 6;
    public const int WarningWidth = 12;
    public const int WarningHeight = 8;
    public const int WarningRingWidth = 19;
    public const int WarningRingHeight = 9;
    public const float PixelsPerUnit = 14f;

    private static Sprite walkA;
    private static Sprite walkB;
    private static Sprite attack;
    private static Sprite flash;
    private static Sprite shadow;
    private static Sprite slam;
    private static Sprite warning;
    private static Sprite warningRing;

    public static Sprite WalkA { get { Ensure(); return walkA; } }
    public static Sprite WalkB { get { Ensure(); return walkB; } }
    public static Sprite Attack { get { Ensure(); return attack; } }
    public static Sprite Flash { get { Ensure(); return flash; } }
    public static Sprite Shadow { get { Ensure(); return shadow; } }
    public static Sprite Slam { get { Ensure(); return slam; } }
    public static Sprite Warning { get { Ensure(); return warning; } }
    public static Sprite WarningRing { get { Ensure(); return warningRing; } }

    /// <summary>Dipanggil bootstrap/di sesi Play berikutnya (domain reload mati).</summary>
    public static void ResetSprites()
    {
        walkA = walkB = attack = flash = shadow = slam = warning = warningRing = null;
    }

    private static void Ensure()
    {
        // Saat Play Mode Options mematikan Domain Reload, sprite runtime bisa
        // menjadi "null palsu" di sesi berikutnya; build ulang kalau perlu.
        if (walkA != null && walkB != null && attack != null &&
            flash != null && shadow != null && slam != null && warning != null &&
            warningRing != null) return;

        walkA = BuildCreature(WalkAMask, "Lemgo_WalkA", false);
        walkB = BuildCreature(WalkBMask, "Lemgo_WalkB", false);
        attack = BuildCreature(AttackMask, "Lemgo_Attack", false);
        flash = BuildCreature(WalkAMask, "Lemgo_Flash", true);
        shadow = BuildSolid(ShadowMask, new Color32(0, 0, 0, 110), "Lemgo_Shadow");
        slam = BuildSolid(SlamMask, new Color32(255, 240, 210, 235), "Lemgo_Slam");
        warning = BuildSolid(WarningMask, new Color32(255, 255, 255, 255), "Lemgo_Warning");
        warningRing = BuildSolid(WarningRingMask, new Color32(255, 255, 255, 255), "Lemgo_WarningRing");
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
            case 'd': return new Color32(66, 78, 62, 255);
            case 's': return new Color32(96, 112, 92, 255);
            case 'S': return new Color32(132, 152, 124, 255);
            case 'l': return new Color32(170, 182, 158, 255);
            case 'b': return new Color32(228, 224, 198, 255);
            case 'B': return new Color32(250, 248, 226, 255);
            case 'e': return new Color32(236, 72, 56, 255);
            case 'g': return new Color32(128, 28, 28, 255);
            case 'm': return new Color32(52, 64, 48, 255);
            default: return PixelPalette.Clear;
        }
    }

    private static readonly string[] WalkAMask =
    {
        "......######...######..#####..",
        "......######...######.#BsBs#..",
        "...###dddsss###dddddd#sBsBsB#.",
        "...#mmmdsslllssddddddsssssss#.",
        "...#mmmsslllllssdddm##sssss#..",
        "..#mmmmslllllllssddm#ddssss#..",
        "..#mmmmslllllllssddm#dddddd#..",
        "...#mmmsslllllsssddm##dddd#...",
        "..#dmmmssslllsssdddm##ddddd#..",
        "..#dmmddsssssssddddmm#d######.",
        "..#ddmSSSsssssddddd#s#seBess#.",
        "...#dSSSSddddddddd#sssseBesss#",
        "...#dSSSSSdddddddd#sssbbbbbbs#",
        "...#dSSSSSdddddddd#ssSbbbbbbs#",
        "....#SSSSSSddddddd#sSSSSSSSss#",
        "....##dSSSSSddddddd#SSSSSSSs#.",
        "......#dSSSSSSddddd##SSSSSs##.",
        ".......#lllSlllldlll#bbbbs#b#.",
        ".......#ll###ll###l#.#bb##.##.",
        "........##...##...##..##...##.",
        "........#....#....#...#.....#.",
        "......................#.......",
    };

    private static readonly string[] WalkBMask =
    {
        ".....######.....######........",
        ".....######.....###########...",
        "...##ddddss#####dddddsBsBs#...",
        "...#mmmdsslllssdddddssBsBsB#..",
        "...#mmmsslllllssdddmsssssss#..",
        "..#mmmmslllllllssddm#sssss#...",
        "..#mmmmslllllllssddm#dssss#...",
        "...#mmmsslllllsssddm#ddddd#...",
        "..#dmmmssslllsssdddm##dddd##..",
        "..#dmmddsssssssddddmm#d######.",
        "..#ddmSSSsssssddddd#s#seBess#.",
        "...#dSSSSddddddddd#sssseBesss#",
        "...#dSSSSSdddddddd#sssbbbbbbs#",
        "...#dSSSSSdddddddd#ssSbbbbbbs#",
        "....#SSSSSSddddddd#sSSSSSSSss#",
        "....##dSSSSSddddddd#SSSSSSSs#.",
        "......#dSSSSSSddddd##SSSSSs##.",
        ".......#lllSlllldlll#bbbbs#b#.",
        ".......#ll###ll###l#.#bb##.##.",
        "........##...##...##..##...##.",
        "........#....#....#...#.....#.",
        "......................#.......",
    };

    private static readonly string[] AttackMask =
    {
        "......######...######.........",
        "......######...######.........",
        "...###dddsss###dddddd##.......",
        "...#mmmdsslllssddddddd#.......",
        "...#mmmsslllllssdddmmmm#......",
        "..#mmmmslllllllssddmmmm#......",
        "..#mmmmslllllllssddmmmm#......",
        "...#mmmsslllllsssddmmmm####...",
        "..#dmmmssslllsssdddmmm#d#gB#..",
        "..#dmmddsssssssddddm##ddd#s##.",
        "..#ddmSSSsssssddddd#sddddd#s#.",
        "...#dSSSSddddddddd#ss#dddd#ss#",
        "...#dSSSSSdddddddd#sssddddd#s#",
        "...#dSSSSSdddddddd#ssS#dddd#s#",
        "....#SSSSSSddddddd#sSSSdddd#s#",
        "....##dSSSSSddddddd#SSS#dsss#.",
        "......#dSSSSSSddddd##SSSssss#.",
        ".......#lllSlllldlll#bbssssss#",
        ".......#ll###ll###l#.#bssssss#",
        "........##...##...##..##sssss#",
        "........#....#....#...#.#sBs#.",
        "......................#.#####.",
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

    private static readonly string[] SlamMask =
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

    private static readonly string[] WarningMask =
    {
        "............",
        "rr..rr..r...",
        "rr..rr..rr..",
        "rr..rr..rrr.",
        "rr..rr..rrr.",
        "rr..rr..rr..",
        "rr..rr..r...",
        "............",
    };

    private static readonly string[] WarningRingMask =
    {
        "........rrr........",
        "...rrrrrrrrrrrrr...",
        "..rrrr.......rrrr..",
        ".rrr...........rrr.",
        "rrrr...........rrrr",
        ".rrr...........rrr.",
        "..rrrr.......rrrr..",
        "...rrrrrrrrrrrrr...",
        "........rrr........",
    };
}
