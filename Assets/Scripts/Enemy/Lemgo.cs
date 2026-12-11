using System.Collections;
using UnityEngine;

/// <summary>
/// Lemgo: musuh tank besar mulai fase 3. Lambat dan sangat tebal, menyerang
/// dengan hantaman berat (damage 5) setelah windup panjang yang terlihat.
/// Perannya menyusahkan player: tubuhnya yang besar menyerap peluru dan
/// menghalangi jalan, sementara musuh lain mendekat. Sprite dan shadow
/// dibuat prosedural oleh <see cref="LemgoArt"/>.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CircleCollider2D))]
public class Lemgo : MonoBehaviour, IDamageable, IGhostTarget
{
    private enum State
    {
        Chase,
        Windup,
        Dead
    }

    [Header("Statistik")]
    [SerializeField, Min(1)] private int maxHealth = 24;
    [SerializeField, Min(0f)] private float moveSpeed = 1.4f;

    [Header("Serangan Hantaman")]
    [SerializeField, Min(0.1f)] private float attackRange = 1.6f;
    [SerializeField, Min(0f)] private float attackDamage = 5f;
    [SerializeField, Min(0.01f)] private float windupTime = 0.8f;
    [SerializeField, Min(0.05f)] private float attackCooldown = 2.8f;
    [SerializeField, Min(0f)] private float hitStunTime = 0.02f;

    [Header("Drop")]
    [SerializeField, Min(0)] private int coinsPerKill = 20;
    [SerializeField, Min(0)] private int orbsPerKill = 3;
    [SerializeField, Min(0.05f)] private float coinScatter = 0.9f;

    [Header("Hindari Rintangan")]
    [SerializeField, Min(0.2f)] private float avoidFeelerLength = 1.3f;
    [SerializeField, Range(20f, 80f)] private float avoidSideAngle = 55f;

    [Header("Visual")]
    [SerializeField] private int sortingOrder = 3;
    [SerializeField, Min(0f)] private float flashTime = 0.07f;
    [SerializeField, Min(0.01f)] private float walkFrameTime = 0.3f;
    [SerializeField, Min(0f)] private float bodyBobAmount = 0.02f;

    private const float BodyLocalY = 0.55f;
    private const float BodyScale = 1.9f;

    private State state = State.Chase;
    private int health;
    private float attackTimer;
    private float windupTimer;
    private float stunTimer;
    private float flashTimer;
    private float animTimer;
    private int animFrame;
    private bool facingRight = true;
    private bool collisionIgnored;
    private bool lastHitFromGhost;

    private readonly RaycastHit2D[] probeHits = new RaycastHit2D[8];
    private ContactFilter2D probeFilter;

    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private Transform bodyVisual;
    private SpriteRenderer bodyRenderer;
    private SpriteRenderer shadowRenderer;
    private SpriteRenderer slamRenderer;
    private Coroutine slamRoutine;
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private Collider2D playerCollider;

    /// <summary>Membuat Lemgo baru di posisi tertentu (dipakai spawner).</summary>
    public static Lemgo Spawn(Vector2 position)
    {
        var go = new GameObject("Lemgo");
        go.transform.position = position;
        return go.AddComponent<Lemgo>();
    }

    /// <summary>Benar kalau masih hidup (dipakai arwah Valentine).</summary>
    public bool IsAlive => state != State.Dead;

    /// <summary>Lemgo bukan boss, jadi boleh dibunuh satu hit oleh arwah.</summary>
    public bool GhostImmune => false;

    public Vector2 GhostPosition => (Vector2)transform.position + new Vector2(0f, 0.6f);

    public void TakeGhostHit()
    {
        TakeHit(9999, true);
    }

    public bool IsDead => state == State.Dead;

    private void Awake()
    {
        health = Mathf.Max(1, maxHealth);

        body = GetComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        bodyCollider = GetComponent<CircleCollider2D>();
        bodyCollider.radius = 0.34f * BodyScale;
        bodyCollider.offset = new Vector2(0f, 0.35f * BodyScale);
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
        shadowGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
        shadowGo.transform.localScale = new Vector3(BodyScale, BodyScale * 0.8f, 1f);
        shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = LemgoArt.Shadow;
        shadowRenderer.sortingOrder = Mathf.Max(0, sortingOrder - 1);
        shadowRenderer.color = new Color(1f, 1f, 1f, 0.9f);

        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(transform, false);
        bodyGo.transform.localPosition = new Vector3(0f, BodyLocalY * BodyScale, 0f);
        bodyGo.transform.localScale = Vector3.one * BodyScale;
        bodyVisual = bodyGo.transform;
        bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
        bodyRenderer.sprite = LemgoArt.WalkA;
        bodyRenderer.sortingOrder = sortingOrder;

        var slamGo = new GameObject("Slam");
        slamGo.transform.SetParent(transform, false);
        slamGo.transform.localPosition = new Vector3(1.5f, 0.9f, 0f);
        slamGo.transform.localScale = Vector3.one * BodyScale;
        slamRenderer = slamGo.AddComponent<SpriteRenderer>();
        slamRenderer.sprite = LemgoArt.Slam;
        slamRenderer.sortingOrder = sortingOrder + 1;
        slamRenderer.enabled = false;
    }

    private bool PlayerAlive => playerHealth != null && !playerHealth.IsDead;

    private void Update()
    {
        if (state == State.Dead) return;

        CachePlayer();

        if (flashTimer > 0f) flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
        if (stunTimer > 0f) stunTimer = Mathf.Max(0f, stunTimer - Time.deltaTime);
        if (attackTimer > 0f) attackTimer = Mathf.Max(0f, attackTimer - Time.deltaTime);

        if (!PlayerAlive)
        {
            state = State.Chase;
            UpdateVisuals(false);
            return;
        }

        Vector2 toPlayer = GetPlayerPoint() - (Vector2)transform.position;
        if (Mathf.Abs(toPlayer.x) > 0.04f) facingRight = toPlayer.x > 0f;

        float distance = toPlayer.magnitude;

        if (state == State.Windup)
        {
            windupTimer -= Time.deltaTime;
            if (windupTimer <= 0f) Strike();
        }
        else if (attackTimer <= 0f && stunTimer <= 0f && distance <= attackRange)
        {
            BeginWindup();
        }

        UpdateVisuals(state != State.Windup && body.linearVelocity.sqrMagnitude > 0.02f);
    }

    private void FixedUpdate()
    {
        if (state == State.Dead)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        if (!PlayerAlive || state == State.Windup || stunTimer > 0f)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toPlayer = GetPlayerPoint() - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude < 0.0001f || toPlayer.magnitude <= attackRange * 0.88f)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 desired = toPlayer.normalized;
        Vector2 steer = ComputeSteer(desired);
        body.linearVelocity = steer * moveSpeed;
    }

    /// <summary>
    /// Steer sederhana: lurus ke player; kalau depan terhalang statis
    /// (batu/pilar/dinding), belok ke sisi yang lebih lega. Lemgo lambat,
    /// jadi versi ringkas pola avoidance Grave Crawler sudah cukup.
    /// </summary>
    private Vector2 ComputeSteer(Vector2 desired)
    {
        if (desired.sqrMagnitude < 0.0001f) return Vector2.zero;
        desired.Normalize();

        Vector2 origin = (Vector2)transform.position + new Vector2(0f, 0.3f * BodyScale);
        float radius = 0.34f * BodyScale;

        if (!StaticHit(origin, desired, avoidFeelerLength, radius, out _))
            return desired;

        Vector2 leftDir = Rotate(desired, avoidSideAngle);
        Vector2 rightDir = Rotate(desired, -avoidSideAngle);
        float leftFree = FreeDistance(origin, leftDir, avoidFeelerLength, radius);
        float rightFree = FreeDistance(origin, rightDir, avoidFeelerLength, radius);
        return leftFree >= rightFree ? leftDir : rightDir;
    }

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
            if (hit.collider.attachedRigidbody != null) continue;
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

    private void BeginWindup()
    {
        state = State.Windup;
        windupTimer = Mathf.Max(0.01f, windupTime);
        body.linearVelocity = Vector2.zero;
        if (bodyRenderer != null) bodyRenderer.sprite = LemgoArt.Attack;
    }

    private void Strike()
    {
        state = State.Chase;
        attackTimer = Mathf.Max(0.05f, attackCooldown);

        float reach = attackRange + 0.4f;
        if (PlayerAlive && Vector2.Distance(GetPlayerPoint(), (Vector2)transform.position) <= reach)
            playerHealth.TakeHit(attackDamage);

        ShowSlam();
    }

    private void UpdateVisuals(bool walking)
    {
        if (bodyRenderer == null || bodyVisual == null) return;

        bodyRenderer.flipX = !facingRight;

        if (flashTimer > 0f)
        {
            bodyRenderer.sprite = LemgoArt.Flash;
            bodyRenderer.color = Color.white;
            bodyVisual.localScale = Vector3.one * BodyScale;
            return;
        }

        if (state == State.Windup)
        {
            // Lengan terangkat + tubuh membesar dan memerah selama windup.
            bodyRenderer.sprite = LemgoArt.Attack;
            float t = 1f - Mathf.Clamp01(windupTimer / Mathf.Max(0.01f, windupTime));
            float grow = BodyScale * (1f + t * 0.12f);
            bodyVisual.localScale = Vector3.one * grow;

            Color tint = Color.Lerp(Color.white, new Color(1.35f, 0.55f, 0.5f), t * 0.7f);
            bodyRenderer.color = tint;

            float offset = facingRight ? 0.18f * BodyScale : -0.18f * BodyScale;
            bodyVisual.localPosition = new Vector3(offset, BodyLocalY * BodyScale, 0f);
            return;
        }

        bodyRenderer.color = Color.white;
        bodyVisual.localScale = Vector3.one * BodyScale;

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

        bodyRenderer.sprite = animFrame == 0 ? LemgoArt.WalkA : LemgoArt.WalkB;

        float bob = walking ? Mathf.Abs(Mathf.Sin(Time.time * 5f)) * bodyBobAmount : 0f;
        bodyVisual.localPosition = new Vector3(0f, BodyLocalY * BodyScale + bob, 0f);
    }

    private void ShowSlam()
    {
        if (slamRenderer == null) return;

        if (slamRoutine != null) StopCoroutine(slamRoutine);
        slamRoutine = StartCoroutine(SlamRoutine());
    }

    private IEnumerator SlamRoutine()
    {
        const float duration = 0.22f;

        slamRenderer.enabled = true;
        slamRenderer.flipX = !facingRight;
        slamRenderer.transform.localPosition = new Vector3(
            facingRight ? 1.5f : -1.5f,
            0.45f,
            0f);

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);

            Color color = slamRenderer.color;
            color.a = 1f - t;
            slamRenderer.color = color;
            slamRenderer.transform.localScale = Vector3.one * BodyScale * Mathf.Lerp(0.9f, 1.5f, t);

            yield return null;
        }

        slamRenderer.enabled = false;
        slamRoutine = null;
    }

    /// <summary>Dipanggil peluru saat mengenai Lemgo.</summary>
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

        flashTimer = Mathf.Max(0.01f, flashTime);
        stunTimer = Mathf.Max(stunTimer, hitStunTime);
    }

    private void Die()
    {
        if (state == State.Dead) return;

        state = State.Dead;
        health = 0;

        if (bodyCollider != null) bodyCollider.enabled = false;
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
        }
        if (slamRenderer != null) slamRenderer.enabled = false;
        if (slamRoutine != null)
        {
            StopCoroutine(slamRoutine);
            slamRoutine = null;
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
            Vector3 offset = Random.insideUnitCircle * 0.5f;
            XpOrb.Spawn(transform.position + offset + new Vector3(0f, 0.4f, 0f), 1);
        }
    }

    private void SpawnCoins()
    {
        int count = Mathf.Max(0, coinsPerKill);
        if (count == 0) return;

        Vector3 origin = transform.position + new Vector3(0f, 0.4f, 0f);
        float scatter = Mathf.Max(0.05f, coinScatter);

        for (int i = 0; i < count; i++)
        {
            Vector3 offset = Random.insideUnitCircle * scatter;
            CoinPickup.Spawn(origin + offset, 1);
        }
    }

    private IEnumerator DeathRoutine()
    {
        const float duration = 0.3f;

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

            transform.localScale = new Vector3(1f + t * 0.3f, Mathf.Max(0.2f, 1f - t * 0.75f), 1f);

            yield return null;
        }

        Destroy(gameObject);
    }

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

        Physics2D.IgnoreCollision(playerCollider, bodyCollider, true);
        collisionIgnored = true;
    }
}
