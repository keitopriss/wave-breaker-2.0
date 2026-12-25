using UnityEngine;

/// <summary>
/// Sprite pixel prosedural untuk Hex Caster: penyihir berjubah ungu dengan
/// mata menyala. Semua frame digambar dari pola teks, jadi tidak butuh aset.
/// Baris pertama pola adalah baris paling bawah (sesuai PixelSurface).
/// </summary>
public static class HexCasterArt
{
    public const int Width = 14;
    public const int Height = 18;
    public const float PixelsPerUnit = 16f;

    private static Sprite idle;
    private static Sprite walk;
    private static Sprite chant;
    private static Sprite flash;
    private static Sprite shadow;

    public static Sprite Idle { get { Ensure(); return idle; } }
    public static Sprite Walk { get { Ensure(); return walk; } }
    public static Sprite Chant { get { Ensure(); return chant; } }
    public static Sprite Flash { get { Ensure(); return flash; } }
    public static Sprite Shadow { get { Ensure(); return shadow; } }

    private static void Ensure()
    {
        // Saat Play Mode Options mematikan Domain Reload, sprite runtime bisa
        // menjadi "null palsu" di sesi berikutnya; build ulang kalau perlu.
        if (idle != null && walk != null && chant != null && flash != null && shadow != null) return;

        idle = Build(IdleMask, "HexCaster_Idle", false);
        walk = Build(WalkMask, "HexCaster_Walk", false);
        chant = Build(ChantMask, "HexCaster_Chant", false);
        flash = Build(IdleMask, "HexCaster_Flash", true);
        shadow = BuildSolid(ShadowMask, "HexCaster_Shadow");
    }

    private static Sprite Build(string[] mask, string name, bool solidWhite)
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

    private static Sprite BuildSolid(string[] mask, string name)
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
                if (line[x] != '.') surface.Px(x, row, new Color32(0, 0, 0, 110));
            }
        }

        return surface.ToSprite(PixelsPerUnit, name);
    }

    private static Color32 Palette(char ch)
    {
        switch (ch)
        {
            case '#': return new Color32(18, 14, 24, 255);
            case 'h': return new Color32(56, 40, 76, 255);
            case 'H': return new Color32(96, 68, 124, 255);
            case 'p': return new Color32(74, 50, 100, 255);
            case 'P': return new Color32(132, 90, 172, 255);
            case 'E': return new Color32(235, 255, 250, 255);
            case 'e': return new Color32(150, 240, 235, 255);
            case 'o': return new Color32(150, 60, 190, 255);
            case 'O': return new Color32(225, 150, 255, 255);
            default: return PixelPalette.Clear;
        }
    }

    // Pola ditulis dari baris bawah ke atas.

    private static readonly string[] IdleMask =
    {
        "..............",
        "...#######....",
        "..#hpppppph#..",
        ".#hpppppppph#.",
        ".#hpppPPppph#.",
        ".#hpppppppph#.",
        ".#hpppPPppph#.",
        ".#hpppppppph#.",
        ".#hpppPPppph#.",
        ".#hhppPPpphh#.",
        "..#hpppppph#..",
        "..#hhHHHHhh#..",
        "...#hHHHHh#...",
        "...#hEhhEh#...",
        "...#hHHHHh#...",
        "...#hHHHHh#...",
        "....#hhhh#....",
        ".....####.....",
    };

    // Frame langkah: jubah miring ke satu sisi dan ujung bawahnya
    // bergeser dari posisi idle, supaya alternasi Idle <-> Walk
    // terlihat sebagai gerakan berjalan.
    private static readonly string[] WalkMask =
    {
        "..............",
        ".....#####....",
        "..#hpppppph#..",
        "..#hpppppppph#",
        "..#hpppPPppph#",
        "..#hpppppppph#",
        "..#hpppPPppph#",
        ".#hpppppppph#.",
        ".#hpppPPppph#.",
        ".#hhppPPpphh#.",
        "..#hpppppph#..",
        "..#hhHHHHhh#..",
        "...#hHHHHh#...",
        "...#hEhhEh#...",
        "...#hHHHHh#...",
        "...#hHHHHh#...",
        "...#hhh#..#####",
        "..###.....#####",
    };

    private static readonly string[] ChantMask =
    {
        "..............",
        "...#######....",
        "..#hpppppph#..",
        ".#hpppppppph#.",
        ".#hpppPPppph#.",
        ".#hpppppppph#o",
        ".#hpppPPppph#O",
        ".#hpppppppphOo",
        ".#hpppPPppph#O",
        ".#hhppPPpphh#o",
        "..#hpppppph#..",
        "..#hhHHHHhh#..",
        "...#hHHHHh#...",
        "...#hEhhEh#...",
        "...#hHHHHh#...",
        "...#hHHHHh#...",
        "....#hhhh#....",
        ".....####.....",
    };

    private static readonly string[] ShadowMask =
    {
        "..............",
        "..##########..",
        ".############.",
        ".############.",
        "..##########..",
    };
}
