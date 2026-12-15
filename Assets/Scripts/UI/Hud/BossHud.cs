using UnityEngine;

/// <summary>
/// Bar HP boss di bawah timer fase. Muncul hanya saat boss/mini boss hidup.
/// Semua digambar procedural dengan gaya pixel yang sama seperti HUD lain.
/// </summary>
public class BossHud : MonoBehaviour
{
    [Header("Tata Letak")]
    [SerializeField, Min(40)] private int barWidth = 220;
    [SerializeField, Min(3)] private int barHeight = 9;
    [SerializeField, Min(1f)] private float pixelsPerUnit = 26f;
    [SerializeField] private int sortingOrder = 110;

    private const int NameScale = 2;

    private Camera cam;
    private SpriteRenderer renderer;
    private Texture2D texture;
    private Sprite sprite;

    private GraveCrawler lastBoss;
    private int lastHealth = -1;

    private void Awake()
    {
        cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        var go = new GameObject("BossBar");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, 1f);

        renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = sortingOrder;
        renderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
    }

    private void LateUpdate()
    {
        if (cam == null) return;

        var boss = BossSpawner.ActiveBoss;
        bool visible = boss != null && !boss.IsDead;

        if (renderer != null) renderer.enabled = visible;
        if (!visible) return;

        int health = boss.CurrentHealth;

        if (boss != lastBoss || health != lastHealth)
        {
            lastBoss = boss;
            lastHealth = health;
            Draw(boss);
        }

        float top = cam.orthographicSize;
        renderer.transform.localPosition = new Vector3(0f, top - 2.6f, 1f);
    }

    private void Draw(GraveCrawler boss)
    {
        int totalHeight = barHeight + 17;
        var surface = new PixelSurface(barWidth, totalHeight);
        surface.Clear(PixelPalette.Clear);

        Color32 nameColor = boss.IsMiniBoss ? PixelPalette.Gold : PixelPalette.RedLight;
        Color32 border = boss.IsMiniBoss ? PixelPalette.Border : PixelPalette.Red;

        PixelFont.DrawCentered(surface, boss.BossName, barWidth / 2, barHeight + 5, nameColor, NameScale, true);

        surface.Panel(barWidth, barHeight, PixelPalette.BarBack, border);

        int maxHealth = Mathf.Max(1, boss.MaxHealth);
        int outerWidth = Mathf.Max(1, barWidth - 4);
        int fillWidth = Mathf.Clamp(Mathf.RoundToInt(outerWidth * (boss.CurrentHealth / (float)maxHealth)), 0, outerWidth);

        if (fillWidth > 0)
            surface.Fill(2, 2, fillWidth, Mathf.Max(1, barHeight - 4), PixelPalette.Red);

        if (texture == null || texture.width != surface.Width || texture.height != surface.Height)
        {
            if (sprite != null) Destroy(sprite);
            if (texture != null) Destroy(texture);

            texture = surface.ToTexture("BossBarTexture");
            sprite = PixelSurface.ToSprite(texture, pixelsPerUnit, "BossBarSprite");
            renderer.sprite = sprite;
            return;
        }

        texture.SetPixels32(surface.Pixels);
        texture.Apply(false, false);
    }
}
