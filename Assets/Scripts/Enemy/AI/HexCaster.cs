using System.Collections;
using UnityEngine;

/// <summary>
/// Hex Caster: musuh penyihir yang menjaga jarak 5-9 unit dari player, berhenti,
/// mengucap mantra (windup terlihat), lalu menembakkan 3 proyektil menyebar.
/// Tujuannya memaksa player terus bergerak dan mengelak.
/// Sprite dibuat prosedural oleh <see cref="HexCasterArt"/>.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CircleCollider2D))]
public class HexCaster : MonoBehaviour, IDamageable, IGhostTarget, IBurnable
{
    private enum State
    {
        Move,
        Chant,
        Dead
    }

    [Header("Statistik")]
    [SerializeField, Min(1)] private int maxHealth = 4;
    [SerializeField, Min(0f)] private float moveSpeed = 2.2f;
    [SerializeField, Min(0f)] private float strafeSpeed = 1.3f;

    [Header("Jarak")]
    [SerializeField, Min(1f)] private float idealMinDistance = 5f;
    [SerializeField, Min(1f)] private float idealMaxDistance = 9f;
    [SerializeField, Min(0.5f)] private float retreatDistance = 3.5f;

    [Header("Serangan")]
    [SerializeField, Min(0.05f)] private float chantTime = 0.7f;
    [SerializeField, Min(0f)] private float aimLockTime = 0.2f;
    [SerializeField, Min(0.1f)] private float fireCooldown = 2.8f;
    [SerializeField, Min(0.1f)] private float projectileSpeed = 5f;
    [SerializeField, Min(1)] private int projectileDamage = 15;
    [SerializeField, Min(1)] private int projectileCount = 3;
    [SerializeField, Range(0f, 45f)] private float spreadAngle = 18f;

    [Header("Hindari Rintangan")]
    [SerializeField, Min(0.2f)] private float avoidFeelerLength = 1f;
    [SerializeField, Range(20f, 80f)] private float avoidSideAngle = 55f;
    [SerializeField, Min(0f)] private float avoidHoldTime = 0.5f;

    [Header("Drop")]
    [SerializeField, Min(0)] private int coinsPerKill = 8;
    [SerializeField, Min(0)] private int orbsPerKill = 2;
    [SerializeField, Min(0.05f)] private float coinScatter = 0.6f;

    [Header("Visual")]
    [SerializeField] private int sortingOrder = 2;
    [SerializeField, Min(0f)] private float flashTime = 0.07f;
    [SerializeField, Min(0.01f)] private float walkFrameTime = 0.22f;

    private const float BodyLocalY = 0.5625f;

    private State state = State.Move;
    private int health;
    private float cooldownTimer;
    private float chantTimer;
    private float flashTimer;
    private float animTimer;
    private int animFrame;
    private bool facingRight = true;
    private Vector2 aimDirection = Vector2.right;

    private int strafeSign = 1;
    private float strafeTimer;
    private float stuckTimer;
    private float dodgeTimer;
    private int dodgeSign = 1;

    // Hindari rintangan (pola sama seperti Spider)
    private readonly RaycastHit2D[] probeHits = new RaycastHit2D[8];
    private ContactFilter2D probeFilter;
    private Vector2 contactNormal;
    private bool hasContactNormal;
    private int avoidSign;
    private float avoidSideTimer;

    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private Transform bodyVisual;
    private SpriteRenderer bodyRenderer;
    private SpriteRenderer shadowRenderer;
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private Collider2D playerCollider;
    private bool collisionIgnored;
    private bool lastHitFromGhost;

    /// <summary>Membuat Hex Caster baru di posisi tertentu (dipakai spawner).</summary>
    public static HexCaster Spawn(Vector2 position)
    {
        var go = new GameObject("HexCaster");
        go.transform.position = position;
        return go.AddComponent<HexCaster>();
    }

    public bool IsDead => state == State.Dead;

    public bool IsAlive => state != State.Dead;

    /// <summary>Hex Caster bukan boss, jadi selalu boleh dibunuh arwah.</summary>
    public bool GhostImmune => false;

    public Vector2 GhostPosition => (Vector2)transform.position + new Vector2(0f, 0.45f);

    public void TakeGhostHit(int damage)
    {
        TakeHit(damage, true);
    }

    private void Awake()
    {
        health = Mathf.Max(1, maxHealth);

        body = GetComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        bodyCollider = GetComponent<CircleCollider2D>();
        bodyCollider.radius = 0.3f;
        bodyCollider.offset = new Vector2(0f, 0.45f);
        bodyCollider.isTrigger = false;

        probeFilter = new ContactFilter2D();
        probeFilter.useTriggers = false;
        probeFilter.SetLayerMask(Physics2D.AllLayers);
        probeFilter.useDepth = false;

        BuildVisuals();
        CachePlayer();
        GhostSpirit.Register(this);
    }

    private void OnDestroy()
    {
        GhostSpirit.Unregister(this);
    }

    private void Start()
    {
        CachePlayer();
        IgnorePlayerCollision();
    }

    private void BuildVisuals()
    {
        var shadowGo = new GameObject("Shadow");
        shadowGo.transform.SetParent(transform, false);
        shadowGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = HexCasterArt.Shadow;
        shadowRenderer.sortingOrder = Mathf.Max(0, sortingOrder - 1);
        shadowRenderer.color = new Color(1f, 1f, 1f, 0.9f);

        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(transform, false);
        bodyGo.transform.localPosition = new Vector3(0f, BodyLocalY, 0f);
        bodyVisual = bodyGo.transform;
        bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
        bodyRenderer.sprite = HexCasterArt.Idle;
        bodyRenderer.sortingOrder = sortingOrder;
    }

    private void Update()
    {
        if (state == State.Dead) return;

        CachePlayer();

        if (flashTimer > 0f) flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
        if (cooldownTimer > 0f) cooldownTimer = Mathf.Max(0f, cooldownTimer - Time.deltaTime);

        if (!PlayerAlive)
        {
            state = State.Move;
            UpdateVisuals(false);
            return;
        }

        Vector2 playerPoint = GetPlayerPoint();
        Vector2 toPlayer = playerPoint - (Vector2)transform.position;
        float distance = toPlayer.magnitude;

        if (Mathf.Abs(toPlayer.x) > 0.04f) facingRight = toPlayer.x > 0f;

        // Ganti arah strafe berkala supaya tidak jadi sasaran diam.
        strafeTimer -= Time.deltaTime;
        if (strafeTimer <= 0f)
        {
            strafeTimer = Random.Range(2f, 3f);
            strafeSign = Random.value < 0.5f ? -1 : 1;
        }

        if (state == State.Chant)
        {
            chantTimer -= Time.deltaTime;

            // Arah masih mengikuti player sampai saat-saat terakhir, lalu terkunci.
            if (chantTimer > aimLockTime)
                aimDirection = (playerPoint - GetMuzzle()).normalized;

            if (chantTimer <= 0f) Fire();
        }
        else if (cooldownTimer <= 0f && CanShoot(distance))
        {
            BeginChant(playerPoint);
        }

        UpdateVisuals(state != State.Chant && body.linearVelocity.sqrMagnitude > 0.02f);
    }

    private void FixedUpdate()
    {
        if (state == State.Dead || !PlayerAlive || state == State.Chant)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toPlayer = GetPlayerPoint() - (Vector2)transform.position;
        float distance = toPlayer.magnitude;
        Vector2 dir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.right;

        Vector2 desired;
        float speed;

        if (distance < retreatDistance)
        {
            // Menjauh sambil menghindar supaya tidak terjepit sudut batu.
            desired = ComputeSteer(-dir);
            speed = moveSpeed;
        }
        else if (distance > idealMaxDistance || !HasLineOfSight())
        {
            // Mendekat sambil menghindar batu/pilar/dinding di depan.
            desired = ComputeSteer(dir);
            speed = moveSpeed;
        }
        else
        {
            desired = Vector2.Perpendicular(dir) * strafeSign;
            speed = strafeSpeed;
        }

        // Keluar dari sudut batu kalau badan hampir tidak bergerak.
        if (dodgeTimer > 0f)
        {
            dodgeTimer -= Time.fixedDeltaTime;
            desired = Vector2.Perpendicular(dir) * dodgeSign;
            speed = strafeSpeed;
        }
        else if (speed >= moveSpeed && body.linearVelocity.magnitude < moveSpeed * 0.25f)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer >= 0.35f)
            {
                stuckTimer = 0f;
                dodgeTimer = 0.45f;
                dodgeSign = Random.value < 0.5f ? -1 : 1;
            }
        }
        else
        {
            stuckTimer = 0f;
        }

        body.linearVelocity = desired * speed;
    }

    /// <summary>
    /// Arah gerak akhir: lurus kalau bersih, memutar ke sisi yang lega kalau
    /// ada batu/pilar/dinding di depan, menyusuri permukaan kalau menempel.
    /// Pola sama seperti Spider.
    /// </summary>
    private Vector2 ComputeSteer(Vector2 desired)
    {
        if (desired.sqrMagnitude < 0.0001f) return Vector2.zero;
        desired.Normalize();

        Vector2 origin = (Vector2)transform.position + new Vector2(0f, 0.45f);
        const float radius = 0.3f;

        if (avoidSideTimer > 0f) avoidSideTimer = Mathf.Max(0f, avoidSideTimer - Time.fixedDeltaTime);

        Vector2 leftDir = Rotate(desired, avoidSideAngle);
        Vector2 rightDir = Rotate(desired, -avoidSideAngle);

        bool frontBlocked = StaticHit(origin, desired, avoidFeelerLength, radius, out RaycastHit2D frontHit);
        float leftFree = FreeDistance(origin, leftDir, avoidFeelerLength, radius);
        float rightFree = FreeDistance(origin, rightDir, avoidFeelerLength, radius);

        int preferredSign = leftFree >= rightFree ? 1 : -1;

        if (frontBlocked)
        {
            // Komit ke satu sisi sebentar supaya tidak goyang di sudut batu.
            if (avoidSideTimer <= 0f || avoidSign == 0)
            {
                avoidSign = preferredSign;
            }
            else
            {
                float committedFree = avoidSign > 0 ? leftFree : rightFree;
                float preferredFree = preferredSign > 0 ? leftFree : rightFree;
                if (preferredFree > committedFree + 0.35f) avoidSign = preferredSign;
            }

            avoidSideTimer = Mathf.Max(0.01f, avoidHoldTime);

            Vector2 sideDir = avoidSign > 0 ? leftDir : rightDir;
            Vector2 steer;

            if (frontHit.collider != null)
            {
                Vector2 normal = frontHit.normal;
                Vector2 tangent = normal.sqrMagnitude > 0.01f
                    ? desired - normal * Vector2.Dot(desired, normal)
                    : Vector2.zero;

                if (tangent.sqrMagnitude < 0.05f)
                {
                    steer = sideDir;
                }
                else
                {
                    tangent.Normalize();
                    if (Vector2.Dot(tangent, sideDir) < 0f) tangent = -tangent;
                    steer = (tangent * 0.65f + sideDir * 0.35f).normalized;
                }
            }
            else
            {
                steer = sideDir;
            }

            hasContactNormal = false;
            return steer;
        }

        // Depan kosong tapi badan masih menempel penghalang: susuri permukaannya.
        if (hasContactNormal && Vector2.Dot(desired, contactNormal) < -0.15f)
        {
            Vector2 slide = desired - contactNormal * Vector2.Dot(desired, contactNormal);
            if (slide.sqrMagnitude > 0.02f)
            {
                slide.Normalize();
                if (avoidSign != 0)
                {
                    Vector2 sideDir = avoidSign > 0 ? leftDir : rightDir;
                    if (Vector2.Dot(slide, sideDir) < 0f) slide = -slide;
                }

                hasContactNormal = false;
                return (slide * 0.85f + desired * 0.15f).normalized;
            }
        }

        hasContactNormal = false;
        return desired;
    }

    /// <summary>Circle cast pendek, hanya peduli collider statis non-trigger (batu/pilar/dinding).</summary>
    private bool StaticHit(Vector2 origin, Vector2 direction, float distance, float radius, out RaycastHit2D best)
    {
        best = default;
        int count = Physics2D.CircleCast(origin, radius, direction, probeFilter, probeHits, distance);

        float bestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = probeHits[i];
            if (hit.collider == null || hit.collider.isTrigger) continue;
            if (hit.collider.attachedRigidbody != null) continue; // player / musuh lain / peluru
            if (hit.distance >= bestDistance) continue;

            bestDistance = hit.distance;
            best = hit;
            found = true;
        }

        return found;
    }

    private float FreeDistance(Vector2 origin, Vector2 direction, float distance, float radius)
    {
        return StaticHit(origin, direction, distance, radius, out RaycastHit2D hit) ? hit.distance : distance;
    }

    private static Vector2 Rotate(Vector2 vector, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (state == State.Dead || collision.rigidbody != null) return;

        Vector2 normal = Vector2.zero;
        int contactCount = collision.contactCount;
        for (int i = 0; i < contactCount; i++)
        {
            normal += collision.GetContact(i).normal;
        }

        if (normal.sqrMagnitude < 0.0001f) return;

        contactNormal = normal.normalized;
        hasContactNormal = true;
    }

    private bool CanShoot(float distance)
    {
        if (distance < idealMinDistance || distance > idealMaxDistance) return false;
        return HasLineOfSight();
    }

    private void BeginChant(Vector2 playerPoint)
    {
        state = State.Chant;
        chantTimer = chantTime;
        aimDirection = (playerPoint - GetMuzzle()).normalized;
        body.linearVelocity = Vector2.zero;
    }

    private void Fire()
    {
        Vector2 muzzle = GetMuzzle();

        int count = Mathf.Max(1, projectileCount);
        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? i / (float)(count - 1) : 0.5f;
            float angle = Mathf.Lerp(-spreadAngle, spreadAngle, t);
            Vector2 dir = Rotate(aimDirection, angle);

            EnemyProjectile.Spawn(muzzle + dir * 0.35f, dir, projectileSpeed, projectileDamage, true);
        }

        state = State.Move;
        cooldownTimer = fireCooldown;
    }

    private Vector2 GetMuzzle()
    {
        return (Vector2)transform.position + new Vector2(0f, 0.85f);
    }

    /// <summary>Ada garis pandang bersih ke player? Batu/pilar menghalangi tembakan.</summary>
    private bool HasLineOfSight()
    {
        Vector2 origin = GetMuzzle();
        Vector2 target = GetPlayerPoint();

        var hits = Physics2D.LinecastAll(origin, target);
        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<PlayerHealth>() != null) return true;
            if (hit.collider.isTrigger) continue;
            return false;
        }

        return true;
    }

    private void UpdateVisuals(bool walking)
    {
        if (bodyRenderer == null || bodyVisual == null) return;

        bodyRenderer.flipX = !facingRight;

        if (flashTimer > 0f)
        {
            bodyRenderer.sprite = HexCasterArt.Flash;
            return;
        }

        if (state == State.Chant)
        {
            bodyRenderer.sprite = HexCasterArt.Chant;
            return;
        }

        if (walking)
        {
            animTimer += Time.deltaTime;
            if (animTimer >= Mathf.Max(0.03f, walkFrameTime))
            {
                animTimer = 0f;
                animFrame = animFrame == 0 ? 1 : 0;
            }
        }
        else
        {
            animTimer = 0f;
            animFrame = 0;
        }

        bodyRenderer.sprite = animFrame == 0 ? HexCasterArt.Idle : HexCasterArt.Walk;
        float bob = walking ? Mathf.Abs(Mathf.Sin(Time.time * 8f)) * 0.02f : 0f;
        bodyVisual.localPosition = new Vector3(0f, BodyLocalY + bob, 0f);
    }

    /// <summary>Dipanggil peluru saat mengenai Hex Caster.</summary>
    public void TakeHit(int damage)
    {
        TakeHit(damage, false);
    }

    /// <summary>Dipanggil peluru/arwah. fromGhost = dibunuh arwah Valentine.</summary>
    public void TakeHit(int damage, bool fromGhost)
    {
        if (state == State.Dead) return;

        lastHitFromGhost = fromGhost;
        health -= Mathf.Max(1, damage);

        if (health <= 0)
        {
            Die();
            return;
        }

        GameAudio.Play("enemy_hit");

        flashTimer = Mathf.Max(0.01f, flashTime);
    }

    /// <summary>Renderer tubuh untuk tint merah efek bakar Scarlett.</summary>
    public SpriteRenderer BurnRenderer => bodyRenderer;

    /// <summary>
    /// Damage bakar dari gelombang api Scarlett: kurangi HP tanpa flash
    /// supaya burn tidak mengunci musuh. Mati karena bakar = kill player biasa.
    /// </summary>
    public bool TakeBurnDamage(int damage)
    {
        if (state == State.Dead) return false;

        lastHitFromGhost = false;
        health -= Mathf.Max(1, damage);

        if (health <= 0)
        {
            Die();
            return false;
        }

        return true;
    }

    private void Die()
    {
        if (state == State.Dead) return;

        state = State.Dead;
        health = 0;

        GameAudio.Play("enemy_die", 1.1f);

        if (bodyCollider != null) bodyCollider.enabled = false;
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
        }

        RunProgress.NotifyKill(transform.position, lastHitFromGhost, false);
        SpawnOrbs();
        SpawnCoins();

        StartCoroutine(DeathRoutine());
    }

    private void SpawnOrbs()
    {
        int count = Mathf.Max(0, orbsPerKill);
        for (int i = 0; i < count; i++)
        {
            Vector3 offset = Random.insideUnitCircle * 0.35f;
            XpOrb.Spawn(transform.position + offset + new Vector3(0f, 0.35f, 0f), 1);
        }
    }

    private void SpawnCoins()
    {
        int count = Mathf.Max(0, coinsPerKill);
        if (count == 0) return;

        Vector3 origin = transform.position + new Vector3(0f, 0.35f, 0f);
        float scatter = Mathf.Max(0.05f, coinScatter);

        for (int i = 0; i < count; i++)
        {
            Vector3 offset = Random.insideUnitCircle * scatter;
            CoinPickup.Spawn(origin + offset, 1);
        }
    }

    private IEnumerator DeathRoutine()
    {
        const float duration = 0.22f;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float alpha = 1f - t;

            if (bodyRenderer != null)
            {
                Color color = bodyRenderer.color;
                color.a = alpha;
                bodyRenderer.color = color;
            }

            if (shadowRenderer != null)
            {
                Color color = shadowRenderer.color;
                color.a = alpha * 0.9f;
                shadowRenderer.color = color;
            }

            transform.localScale = new Vector3(1f + t * 0.35f, Mathf.Max(0.2f, 1f - t * 0.8f), 1f);
            yield return null;
        }

        Destroy(gameObject);
    }

    private bool PlayerAlive => playerHealth != null && !playerHealth.IsDead;

    private Vector2 GetPlayerPoint()
    {
        if (playerCollider != null) return playerCollider.bounds.center;
        if (playerTransform != null) return (Vector2)playerTransform.position + new Vector2(0f, -0.62f);
        return transform.position;
    }

    private void CachePlayer()
    {
        if (playerHealth == null) playerHealth = PlayerHealth.Instance;

        if (playerTransform == null && playerHealth != null)
            playerTransform = playerHealth.transform;

        if (playerCollider == null && playerTransform != null)
            playerCollider = playerTransform.GetComponent<Collider2D>();

        if (!collisionIgnored) IgnorePlayerCollision();
    }

    private void IgnorePlayerCollision()
    {
        if (collisionIgnored || playerCollider == null || bodyCollider == null) return;

        // Jangan saling mendorong secara fisik; jarak diatur oleh AI.
        Physics2D.IgnoreCollision(playerCollider, bodyCollider, true);
        collisionIgnored = true;
    }
}
