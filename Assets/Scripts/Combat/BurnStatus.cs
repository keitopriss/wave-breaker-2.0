using UnityEngine;

/// <summary>
/// Efek bakar dari gelombang api Scarlett: 3 damage per detik selama 3 detik.
/// Damage diberikan 1 poin setiap 1/3 detik lewat IBurnable.TakeBurnDamage
/// (tanpa flash/stun, jadi tidak mengunci musuh). Kena gelombang lagi saat
/// masih terbakar hanya menyegarkan durasi — tidak menumpuk.
/// Visual: api kecil berkedip di atas musuh + tint merah lembut pada tubuh.
/// Sprite api dibuat procedural (PixelSurface), tanpa aset tambahan.
/// </summary>
[DisallowMultipleComponent]
public class BurnStatus : MonoBehaviour
{
    public const float DamagePerSecond = 3f;
    public const float BurnDuration = 3f;
    private const float TickInterval = 1f / DamagePerSecond;

    private const float FlamePixelsPerUnit = 20f;
    private const float FlameGap = 0.12f;

    private const float TintMin = 0.28f;
    private const float TintMax = 0.52f;
    private const float TintSpeed = 15f;
    private const float ColorEpsilon = 0.002f;

    private static readonly Color BurnTint = new Color(1f, 0.42f, 0.22f, 1f);

    // Api kecil 7x10 di atas kepala musuh (baris atas dulu).
    private static readonly string[] FlameMask =
    {
        "...#...",
        "..#o#..",
        "..#o#..",
        ".#oor#.",
        ".#oyr#.",
        "#ooyoor",
        "#oyyoor",
        ".#ywy#.",
        "..#y#..",
        "...#..."
    };

    private static readonly Color32 EmberColor = new Color32(130, 34, 22, 255);
    private static readonly Color32 OrangeColor = new Color32(244, 134, 40, 255);
    private static readonly Color32 YellowColor = new Color32(255, 190, 72, 255);
    private static readonly Color32 CoreColor = new Color32(255, 242, 178, 255);

    private static Sprite cachedFlameSprite;

    private IBurnable target;
    private SpriteRenderer flameRenderer;
    private float remaining;
    private float tickTimer;
    private float phase;
    private bool burning;
    private bool hasBaseColor;
    private Color baseColor;
    private Color lastApplied;

    /// <summary>True selama efek bakar masih aktif (dipakai untuk pengecekan/debug).</summary>
    public bool IsBurning => burning;

    /// <summary>Sisa durasi bakar dalam detik.</summary>
    public float Remaining => burning ? Mathf.Max(0f, remaining) : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Domain reload bisa dimatikan; sprite procedural sesi lama harus
        // dibuat ulang di sesi Play baru.
        cachedFlameSprite = null;
    }

    /// <summary>
    /// Bakar musuh selama 3 detik (atau segarkan durasinya kalau sudah
    /// terbakar). Aman dipanggil untuk musuh yang sudah mati.
    /// </summary>
    public static void Ignite(IBurnable victim)
    {
        if (!(victim is Component component) || component == null) return;
        if (!victim.IsAlive) return;

        BurnStatus burn = component.GetComponent<BurnStatus>();
        if (burn == null) burn = component.gameObject.AddComponent<BurnStatus>();
        burn.StartBurn(victim);
    }

    private void StartBurn(IBurnable victim)
    {
        bool fresh = !burning || target == null || !target.IsAlive;
        target = victim;

        if (fresh)
        {
            // Tick pertama 1/3 detik setelah api pertama kali menyentuh.
            tickTimer = 0f;
            phase = Random.value * 6f;
            hasBaseColor = false;
        }

        remaining = BurnDuration;
        burning = true;
        EnsureFlame();
        if (flameRenderer != null) flameRenderer.enabled = true;
    }

    private void EnsureFlame()
    {
        if (flameRenderer != null) return;

        var go = new GameObject("BurnFlame");
        go.transform.SetParent(transform, false);

        flameRenderer = go.AddComponent<SpriteRenderer>();
        flameRenderer.sprite = FlameSprite;
        flameRenderer.enabled = false;

        SpriteRenderer body = target != null ? target.BurnRenderer : null;
        flameRenderer.sortingOrder = body != null ? body.sortingOrder + 1 : 7;
    }

    private void Update()
    {
        if (!burning) return;

        // Saat jeda Time.deltaTime == 0: durasi dan tick ikut berhenti.
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (target == null || !target.IsAlive)
        {
            // Musuh mati oleh tembakan lain saat masih terbakar: jangan
            // kembalikan warna tubuh (biar animasi mati musuh yang atur).
            End(false);
            return;
        }

        remaining -= dt;
        tickTimer += dt;

        int safety = 0;
        while (tickTimer >= TickInterval && burning && safety < 8)
        {
            tickTimer -= TickInterval;
            safety++;

            if (!target.TakeBurnDamage(1))
            {
                End(false);
                return;
            }
        }

        if (remaining <= 0f) End(true);
    }

    private void LateUpdate()
    {
        if (!burning || target == null) return;

        SpriteRenderer body = target.BurnRenderer;
        float now = Time.time;

        if (body != null)
        {
            // Selalu bandingkan dengan warna yang terakhir kita pasang. Kalau
            // musuh mengganti warnanya sendiri (flash, windup, rage), warna
            // barunya dianggap warna dasar yang baru.
            Color current = body.color;
            if (!hasBaseColor || !SameColor(current, lastApplied))
            {
                baseColor = current;
                hasBaseColor = true;
            }

            float pulse = Mathf.Lerp(TintMin, TintMax, 0.5f + 0.5f * Mathf.Sin(now * TintSpeed + phase));
            Color tinted = Color.Lerp(baseColor, BurnTint, pulse);
            tinted.a = baseColor.a;
            body.color = tinted;
            lastApplied = tinted;
        }

        if (flameRenderer != null && flameRenderer.enabled)
        {
            float top = body != null
                ? body.bounds.max.y
                : transform.position.y + 0.5f;
            float centerX = body != null ? body.bounds.center.x : transform.position.x;
            float bob = Mathf.Sin(now * 15f + phase) * 0.035f;

            flameRenderer.transform.position = new Vector3(centerX, top + FlameGap + bob, transform.position.z);
            flameRenderer.flipX = (Mathf.FloorToInt(now * 11f + phase) & 1) == 0;

            float scale = 1f + 0.08f * Mathf.Sin(now * 19f + phase);
            flameRenderer.transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private void End(bool restoreTint)
    {
        burning = false;
        remaining = 0f;
        tickTimer = 0f;

        if (flameRenderer != null) flameRenderer.enabled = false;

        if (restoreTint && hasBaseColor && target != null)
        {
            SpriteRenderer body = target.BurnRenderer;
            if (body != null) body.color = baseColor;
        }

        hasBaseColor = false;
    }

    private static bool SameColor(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < ColorEpsilon &&
               Mathf.Abs(a.g - b.g) < ColorEpsilon &&
               Mathf.Abs(a.b - b.b) < ColorEpsilon &&
               Mathf.Abs(a.a - b.a) < ColorEpsilon;
    }

    /// <summary>Sprite api kecil procedural, dibuat sekali per sesi Play.</summary>
    private static Sprite FlameSprite
    {
        get
        {
            if (cachedFlameSprite != null) return cachedFlameSprite;

            int width = FlameMask[0].Length;
            int height = FlameMask.Length;
            var surface = new PixelSurface(width, height);

            for (int row = 0; row < height; row++)
            {
                string line = FlameMask[row];
                int y = height - 1 - row;

                for (int x = 0; x < width; x++)
                {
                    Color32 color;
                    if (!TryFlameColor(line[x], out color)) continue;
                    surface.Px(x, y, color);
                }
            }

            cachedFlameSprite = surface.ToSprite(FlamePixelsPerUnit, "BurnFlameSprite");
            return cachedFlameSprite;
        }
    }

    private static bool TryFlameColor(char cell, out Color32 color)
    {
        switch (cell)
        {
            case '#': color = EmberColor; return true;
            case 'o': color = OrangeColor; return true;
            case 'y': color = YellowColor; return true;
            case 'w': color = CoreColor; return true;
            default: color = default; return false;
        }
    }
}
