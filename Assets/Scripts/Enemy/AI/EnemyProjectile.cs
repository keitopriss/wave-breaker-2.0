using UnityEngine;

/// <summary>
/// Proyektil boss: melaju lurus ke arah player, memberi damage saat kena,
/// lalu hancur. Hancur juga saat menabrak dinding atau setelah lifetime.
/// Sprite dibuat prosedural supaya tidak perlu aset.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CircleCollider2D))]
public class EnemyProjectile : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float lifetime = 4f;

    private int damage = 8;
    private bool hexStyle;
    private SpriteRenderer orbRenderer;
    private static Sprite orbSprite;
    private static Sprite hexOrbSprite;

    public static EnemyProjectile Spawn(Vector2 origin, Vector2 direction, float speed, int damage, bool hex = false)
    {
        GameAudio.Play("enemy_cast");

        var go = new GameObject("EnemyProjectile");
        go.transform.position = origin;

        var projectile = go.AddComponent<EnemyProjectile>();
        projectile.Initialize(direction, speed, damage, hex);
        return projectile;
    }

    private void Awake()
    {
        var body = GetComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var collider = GetComponent<CircleCollider2D>();
        collider.isTrigger = true;
        collider.radius = 0.16f;

        orbRenderer = gameObject.AddComponent<SpriteRenderer>();
        orbRenderer.sprite = GetOrbSprite(false);
        orbRenderer.sortingOrder = 7;
    }

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }

    public void Initialize(Vector2 direction, float speed, int damageAmount, bool hex = false)
    {
        damage = Mathf.Max(1, damageAmount);
        hexStyle = hex;

        if (orbRenderer != null) orbRenderer.sprite = GetOrbSprite(hexStyle);

        Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

        var body = GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = dir * Mathf.Max(0.1f, speed);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Jangan kena boss/spider/hex caster lain.
        if (other.GetComponentInParent<Spider>() != null) return;
        if (other.GetComponentInParent<HexCaster>() != null) return;

        var player = other.GetComponentInParent<PlayerHealth>();
        if (player != null)
        {
            player.TakeHit(damage);
            Destroy(gameObject);
            return;
        }

        // Abaikan trigger lain (orb, koin, dll).
        if (other.isTrigger) return;

        Destroy(gameObject);
    }

    private static Sprite GetOrbSprite(bool hex)
    {
        if (hex)
        {
            if (hexOrbSprite != null) return hexOrbSprite;
        }
        else if (orbSprite != null)
        {
            return orbSprite;
        }

        var surface = new PixelSurface(7, 7);
        surface.Clear(PixelPalette.Clear);

        Color32 outer = hex ? new Color32(72, 20, 110, 255) : new Color32(120, 18, 26, 255);
        Color32 mid = hex ? new Color32(168, 72, 232, 255) : new Color32(232, 72, 48, 255);
        Color32 core = hex ? new Color32(214, 196, 255, 255) : new Color32(255, 206, 120, 255);

        for (int y = 0; y < 7; y++)
        {
            for (int x = 0; x < 7; x++)
            {
                int dx = x - 3;
                int dy = y - 3;
                int dist = dx * dx + dy * dy;

                if (dist > 9) continue;
                if (dist <= 1) surface.Px(x, y, core);
                else if (dist <= 4) surface.Px(x, y, mid);
                else surface.Px(x, y, outer);
            }
        }

        Sprite sprite = surface.ToSprite(20f, hex ? "HexProjectileSprite" : "EnemyProjectileSprite");

        if (hex) hexOrbSprite = sprite;
        else orbSprite = sprite;

        return sprite;
    }
}
