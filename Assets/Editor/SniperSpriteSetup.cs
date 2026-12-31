using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menggambar sprite sniper (side + diag) secara procedural ke
/// Resources/Weapon dengan gaya yang sama seperti pistol/shotgun/rifle:
/// kanvas 40x24, PPU 16, pivot di gagang (6,10). Dijalankan lewat menu
/// Tools > Wave Breaker > Setup Sniper Sprite atau batchmode -executeMethod
/// SniperSpriteSetup.Run. Hasilnya adalah file PNG biasa; jalankan sekali
/// saja (menjalankan ulang menimpa dengan gambar yang sama).
/// </summary>
public static class SniperSpriteSetup
{
    private const int W = 40;
    private const int H = 24;
    private const int GripX = 6;
    private const int GripY = 10;
    private const string Folder = "Assets/Resources/Weapon";

    [MenuItem("Tools/Wave Breaker/Setup Sniper Sprite")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[SniperSpriteSetup] Keluar dari Play Mode dulu sebelum membuat sprite sniper.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(Folder))
        {
            Debug.LogError("[SniperSpriteSetup] Folder " + Folder + " tidak ditemukan; setup dibatalkan.");
            return;
        }

        PixelSurface side = DrawSide();
        SaveSprite(side, "sniper_side.png");
        SaveSprite(Rotate(side, 20f), "sniper_diag_up.png");
        SaveSprite(Rotate(side, -20f), "sniper_diag_down.png");

        AssetDatabase.Refresh();
        Debug.Log("[SniperSpriteSetup] Selesai: sniper_side/diag_up/diag_down dibuat di " + Folder + ".");
    }

    private static PixelSurface DrawSide()
    {
        var s = new PixelSurface(W, H);

        var outline = new Color32(26, 24, 32, 255);
        var metalDark = new Color32(52, 54, 66, 255);
        var metal = new Color32(92, 98, 116, 255);
        var metalLight = new Color32(168, 176, 196, 255);
        var wood = new Color32(122, 80, 48, 255);
        var woodDark = new Color32(84, 54, 32, 255);
        var woodLight = new Color32(156, 110, 70, 255);
        var brass = new Color32(214, 170, 84, 255);
        var glass = new Color32(70, 180, 200, 255);
        var black = new Color32(18, 16, 22, 255);

        // Popor kayu (kiri) + plat ujungnya.
        s.Fill(0, 6, 2, 9, woodDark);
        s.Fill(0, 14, 2, 1, woodLight);
        s.Fill(2, 8, 7, 5, wood);
        s.Fill(2, 12, 7, 1, woodLight);
        s.Fill(2, 8, 7, 1, woodDark);
        s.Fill(3, 13, 6, 2, wood);

        // Gagang pistol di bawah receiver (pivot sprite ada di (6,10)).
        s.Fill(5, 8, 3, 2, wood);
        s.Fill(6, 3, 3, 6, woodDark);
        s.Fill(6, 7, 1, 2, woodLight);

        // Pelindung picu + picu.
        s.Fill(9, 6, 3, 1, outline);
        s.Fill(10, 7, 1, 2, outline);

        // Receiver logam.
        s.Fill(8, 9, 13, 5, metalDark);
        s.Fill(9, 10, 11, 3, metal);
        s.Fill(9, 13, 11, 1, metalLight);
        s.Fill(9, 9, 11, 1, outline);
        s.Fill(9, 13, 2, 1, brass);

        // Magazine di bawah receiver.
        s.Fill(13, 5, 4, 4, outline);
        s.Fill(14, 6, 2, 2, metalDark);
        s.Fill(13, 5, 4, 1, brass);

        // Rel + scope di atas receiver.
        s.Fill(10, 14, 12, 1, outline);
        s.Fill(12, 14, 2, 2, outline);
        s.Fill(18, 14, 2, 2, outline);
        s.Fill(10, 16, 11, 3, outline);
        s.Fill(11, 17, 9, 1, metal);
        s.Fill(11, 16, 1, 3, brass);
        s.Fill(19, 16, 1, 3, brass);
        s.Px(20, 17, glass);

        // Laras panjang + handguard berventilasi + bipod terlipat.
        s.Fill(20, 10, 18, 2, metalDark);
        s.Fill(20, 11, 18, 1, metalLight);
        s.Fill(24, 8, 10, 2, metalDark);
        s.Px(26, 8, metalLight);
        s.Px(29, 8, metalLight);
        s.Px(32, 8, metalLight);
        s.Fill(30, 6, 1, 2, outline);
        s.Fill(33, 6, 1, 2, outline);

        // Muzzle brake di ujung laras (x=38..39, 33 px dari gagang).
        s.Fill(38, 10, 2, 3, outline);
        s.Px(39, 11, black);
        s.Px(38, 12, metalLight);

        return s;
    }

    /// <summary>Rotasi nearest-neighbour mengelilingi titik gagang (untuk sprite diag).</summary>
    private static PixelSurface Rotate(PixelSurface src, float degrees)
    {
        var dst = new PixelSurface(W, H);
        double rad = degrees * Mathf.Deg2Rad;
        double cos = System.Math.Cos(rad);
        double sin = System.Math.Sin(rad);

        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                double dx = x - GripX;
                double dy = y - GripY;

                // Inverse mapping: putar balik vektor tujuan untuk mengambil sampel sumber.
                double rx = dx * cos + dy * sin;
                double ry = -dx * sin + dy * cos;

                int sx = Mathf.RoundToInt(GripX + (float)rx);
                int sy = Mathf.RoundToInt(GripY + (float)ry);
                if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue;

                dst.Px(x, y, src.Pixels[sy * W + sx]);
            }
        }

        return dst;
    }

    private static void SaveSprite(PixelSurface surface, string fileName)
    {
        string path = Folder + "/" + fileName;
        Texture2D texture = surface.ToTexture(Path.GetFileNameWithoutExtension(fileName));

        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 16f;
        importer.spritePivot = new Vector2(GripX / (float)W, GripY / (float)H);
        importer.filterMode = FilterMode.Point;
        importer.SaveAndReimport();

        // Unity 6 tidak lagi mengekspos spriteAlignment lewat API
        // TextureImporter, padahal pivot custom hanya dihormati kalau
        // alignment == Custom (9) di file .meta. Patch baris alignment
        // utama (indent 2 spasi, bukan yang di dalam spriteSheet).
        string metaPath = path + ".meta";
        string meta = File.ReadAllText(metaPath);
        const string needle = "\n  alignment: 0\n";
        int at = meta.IndexOf(needle, StringComparison.Ordinal);
        if (at >= 0)
        {
            meta = meta.Substring(0, at) + "\n  alignment: 9\n" + meta.Substring(at + needle.Length);
            File.WriteAllText(metaPath, meta);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
    }
}
