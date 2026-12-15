using UnityEngine;

/// <summary>
/// Kanvas pixel sederhana: buffer warna yang bisa digambar lalu diubah
/// menjadi Texture2D/Sprite. Dipakai HUD dan kartu level up.
/// Koordinat (0,0) ada di kiri bawah.
/// </summary>
public sealed class PixelSurface
{
    public readonly int Width;
    public readonly int Height;
    public readonly Color32[] Pixels;

    public PixelSurface(int width, int height)
    {
        Width = Mathf.Max(1, width);
        Height = Mathf.Max(1, height);
        Pixels = new Color32[Width * Height];
    }

    public void Clear(Color32 color)
    {
        for (int i = 0; i < Pixels.Length; i++) Pixels[i] = color;
    }

    public void Px(int x, int y, Color32 color)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return;
        Pixels[y * Width + x] = color;
    }

    public void Fill(int x, int y, int w, int h, Color32 color)
    {
        for (int yy = y; yy < y + h; yy++)
        {
            for (int xx = x; xx < x + w; xx++)
                Px(xx, yy, color);
        }
    }

    public void Frame(int x, int y, int w, int h, Color32 color)
    {
        for (int xx = x; xx < x + w; xx++)
        {
            Px(xx, y, color);
            Px(xx, y + h - 1, color);
        }

        for (int yy = y; yy < y + h; yy++)
        {
            Px(x, yy, color);
            Px(x + w - 1, yy, color);
        }
    }

    /// <summary>Panel dengan sudut terpotong 1 px supaya terlihat membulat.</summary>
    public void Panel(int w, int h, Color32 fill, Color32 border, bool cutCorners = true)
    {
        Fill(0, 0, w, h, border);
        Fill(1, 1, w - 2, h - 2, fill);

        if (!cutCorners) return;

        Px(0, 0, default);
        Px(w - 1, 0, default);
        Px(0, h - 1, default);
        Px(w - 1, h - 1, default);
    }

    public Texture2D ToTexture(string name = "PixelSurface")
    {
        var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        texture.SetPixels32(Pixels);
        texture.Apply(false, false);
        return texture;
    }

    public Sprite ToSprite(float pixelsPerUnit, string name = "PixelSprite")
    {
        return ToSprite(ToTexture(name), pixelsPerUnit, name);
    }

    public static Sprite ToSprite(Texture2D texture, float pixelsPerUnit, string name = "PixelSprite")
    {
        var sprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit,
            0u,
            SpriteMeshType.FullRect);

        sprite.name = name;
        return sprite;
    }
}
