using UnityEngine;

/// <summary>Ikon pixel untuk kartu upgrade.</summary>
public static class PixelIcons
{
    private static readonly string[] Bullet =
    {
        "...###...",
        "..#+++#..",
        "..#+++#..",
        ".#+++++#.",
        ".#+++++#.",
        ".#+++++#.",
        ".#+++++#.",
        ".#+++++#.",
        ".#+++++#.",
        "..#+++#..",
        "...###..."
    };

    private static readonly string[] Lightning =
    {
        ".....##..",
        "....##...",
        "...##....",
        "..#####..",
        "....##...",
        "...##....",
        "..##.....",
        ".##......"
    };

    private static readonly string[] Boot =
    {
        "..##.....",
        "..##.....",
        "..##.....",
        "..##.....",
        "..##.....",
        "..####...",
        ".#####...",
        "######..."
    };

    private static readonly string[] Heart =
    {
        ".##...##.",
        "#########",
        "#########",
        "#########",
        ".#######.",
        "..#####..",
        "...###...",
        "....#...."
    };

    private static readonly string[] Magazine =
    {
        ".#.#.#.",
        ".#.#.#.",
        ".#.#.#.",
        ".#.#.#.",
        ".#.#.#.",
        ".#.#.#.",
        ".#.#.#."
    };

    private static readonly string[] Reload =
    {
        "..#####..",
        ".#.....#.",
        "#.......#",
        "#......##",
        "#.....###",
        "#.......#",
        ".#.....#.",
        "..#####.."
    };

    private static readonly string[] Arrow =
    {
        "......#..",
        "......##.",
        "########.",
        "#########",
        "########.",
        "......##.",
        "......#.."
    };

    private static readonly string[] Magnet =
    {
        ".##...##.",
        ".##...##.",
        ".##...##.",
        ".##...##.",
        ".##...##.",
        "..#####..",
        "...###...",
        "........."
    };

    public static void Draw(PixelSurface surface, UpgradeIcon icon, int centerX, int centerY, int scale = 2)
    {
        string[] pattern = PatternFor(icon);
        if (pattern == null) return;

        int width = 0;
        for (int i = 0; i < pattern.Length; i++) width = Mathf.Max(width, pattern[i].Length);

        int x0 = centerX - (width * scale) / 2;
        int y0 = centerY - (pattern.Length * scale) / 2;

        // y0 adalah baris paling bawah; gambar dari baris atas.
        for (int row = 0; row < pattern.Length; row++)
        {
            string line = pattern[row];

            for (int col = 0; col < line.Length; col++)
            {
                char c = line[col];
                if (c == '.') continue;

                Color32 color = c switch
                {
                    '#' => PixelPalette.Gold,
                    '+' => new Color32(255, 244, 200, 255),
                    '-' => new Color32(140, 92, 34, 255),
                    _ => PixelPalette.Gold
                };

                surface.Fill(
                    x0 + col * scale,
                    y0 + (pattern.Length - 1 - row) * scale,
                    scale,
                    scale,
                    color);
            }
        }
    }

    private static string[] PatternFor(UpgradeIcon icon)
    {
        switch (icon)
        {
            case UpgradeIcon.Damage: return Bullet;
            case UpgradeIcon.FireRate: return Lightning;
            case UpgradeIcon.MoveSpeed: return Boot;
            case UpgradeIcon.MaxHealth: return Heart;
            case UpgradeIcon.Magazine: return Magazine;
            case UpgradeIcon.Reload: return Reload;
            case UpgradeIcon.BulletSpeed: return Arrow;
            case UpgradeIcon.Pickup: return Magnet;
            default: return Bullet;
        }
    }
}
