using UnityEngine;

/// <summary>
/// Efek sekali pakai saat tanah dihantam (hentak bumi Lemgo):
/// cincin gelombang merah-cokelat yang membesar lalu memudar,
/// plus serpihan batu/tanah piksel yang menyebar ke luar.
/// Hidup ±0,45 detik lalu menghancurkan dirinya sendiri.
/// </summary>
public class SlamBurst : MonoBehaviour
{
    private const float Duration = 0.45f;
    private const int DebrisCount = 12;
    private const int SortingOrder = 1;

    private static Sprite ringSprite;
    private static Sprite debrisSprite;

    private float age;
    private float radius = 3f;

    private SpriteRenderer ringRenderer;
    private readonly SpriteRenderer[] debrisRenderers = new SpriteRenderer[DebrisCount];
    private readonly Vector2[] debrisVelocities = new Vector2[DebrisCount];

    /// <summary>Membuat efek hentakan di titik tertentu.</summary>
    public static void Spawn(Vector3 center, float slamRadius)
    {
        GameAudio.Play("slam");

        var go = new GameObject("SlamBurst");
        go.transform.position = new Vector3(center.x, center.y, center.z);

        var burst = go.AddComponent<SlamBurst>();
        burst.radius = Mathf.Max(0.5f, slamRadius);
        burst.Build();
    }

    /// <summary>Dipanggil bootstrap/di sesi Play berikutnya (domain reload mati).</summary>
    public static void ResetSprites()
    {
        ringSprite = null;
        debrisSprite = null;
    }

    private void Build()
    {
        EnsureSprites();

        // Cincin gelombang: sprite selebar 2 unit (radius 1), diskalakan
        // dari kecil ke selebar radius hantaman.
        var ringGo = new GameObject("Ring");
        ringGo.transform.SetParent(transform, false);

        ringRenderer = ringGo.AddComponent<SpriteRenderer>();
        ringRenderer.sprite = ringSprite;
        ringRenderer.sortingOrder = SortingOrder;
        ringRenderer.color = new Color(0.72f, 0.38f, 0.2f, 0.9f);

        // Serpihan tanah menyebar radial, sedikit ke atas lalu jatuh.
        for (int i = 0; i < DebrisCount; i++)
        {
            float angle = (i / (float)DebrisCount) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            debrisVelocities[i] = direction * Random.Range(2.2f, 4.2f)
                + new Vector2(0f, Random.Range(1f, 2.2f));

            var debrisGo = new GameObject("Debris");
            debrisGo.transform.SetParent(transform, false);
            debrisGo.transform.position = transform.position
                + new Vector3(direction.x, direction.y, 0f) * Random.Range(0.1f, 0.5f);

            var renderer = debrisGo.AddComponent<SpriteRenderer>();
            renderer.sprite = debrisSprite;
            renderer.sortingOrder = SortingOrder;

            float shade = Random.Range(0.45f, 0.85f);
            renderer.color = new Color(0.55f * shade + 0.25f, 0.34f * shade + 0.14f, 0.18f * shade + 0.08f, 1f);

            float s = Random.Range(0.08f, 0.16f);
            debrisGo.transform.localScale = new Vector3(s, s, 1f);

            debrisRenderers[i] = renderer;
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / Duration);

        if (ringRenderer != null)
        {
            float diameter = Mathf.Lerp(0.4f, radius * 2f, 1f - (1f - t) * (1f - t));
            ringRenderer.transform.localScale = new Vector3(diameter, diameter * 0.55f, 1f);

            Color color = ringRenderer.color;
            color.a = 0.9f * (1f - t);
            ringRenderer.color = color;
        }

        for (int i = 0; i < DebrisCount; i++)
        {
            var renderer = debrisRenderers[i];
            if (renderer == null) continue;

            debrisVelocities[i] += new Vector2(0f, -7f) * Time.deltaTime;
            renderer.transform.position += (Vector3)debrisVelocities[i] * Time.deltaTime;

            Color color = renderer.color;
            color.a = 1f - t;
            renderer.color = color;
        }

        if (age >= Duration) Destroy(gameObject);
    }

    private static void EnsureSprites()
    {
        if (ringSprite != null && debrisSprite != null) return;

        // Cincin piksel 17x17 di PixelsPerUnit 8 (lebar sprite = ±2 unit).
        var ringSurface = new PixelSurface(17, 17);
        ringSurface.Clear(PixelPalette.Clear);

        for (int y = 0; y < 17; y++)
        {
            for (int x = 0; x < 17; x++)
            {
                float dx = x - 8;
                float dy = y - 8;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                if (distance >= 6.5f && distance <= 8f)
                    ringSurface.Px(x, y, new Color32(255, 255, 255, 255));
            }
        }

        ringSprite = ringSurface.ToSprite(8.5f, "SlamBurst_Ring");

        // Serpihan: persegi kecil 3x3.
        var debrisSurface = new PixelSurface(3, 3);
        debrisSurface.Clear(PixelPalette.Clear);
        debrisSurface.Fill(0, 0, 3, 3, new Color32(255, 255, 255, 255));
        debrisSurface.Px(0, 2, PixelPalette.Clear);
        debrisSurface.Px(2, 0, PixelPalette.Clear);

        debrisSprite = debrisSurface.ToSprite(16f, "SlamBurst_Debris");
    }
}
