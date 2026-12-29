using System.Collections;
using UnityEngine;

/// <summary>
/// Ghost: musuh fase 4+ yang menguji kewaspadaan visual dan prioritas target.
/// Saat mendekat ia menghilang (transparan), lalu muncul tiba-tiba di dekat
/// player dan menebas. Selama menghilang ia tetap bisa ditembak, tapi sulit
/// dilihat. Sprite dibuat prosedural oleh <see cref="GhostArt"/>.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CircleCollider2D))]
public class Ghost : MonoBehaviour, IDamageable, IGhostTarget, IBurnable
{
    private enum State
    {
        Chase,
        Vanish,
        Appear,
        Slash,
        Recover,
        Dead
    }

    [Header("Statistik")]
    [SerializeField, Min(1)] private int maxHealth = 10;
    [SerializeField, Min(0f)] private float moveSpeed = 2.2f;
    [SerializeField, Min(0f)] private float vanishDriftSpeed = 1.1f;

    [Header("Menghilang & Muncul")]
    [SerializeField, Min(0.1f)] private float vanishRange = 6f;
    [SerializeField, Min(0.05f)] private float vanishTime = 0.9f;
    [SerializeField, Range(0f, 1f)] private float vanishAlpha = 0.12f;
    [SerializeField, Min(0.1f)] private float fadeInTime = 0.3f;
    [SerializeField, Min(0.5f)] private float appearMinDistance = 1.4f;
    [SerializeField, Min(0.5f)] private float appearMaxDistance = 2.4f;
    [SerializeField, Min(0f)] private float slashApproachSpeed = 2f;

    [Header("Tebasan")]
    [SerializeField, Min(0.1f)] private float attackRange = 1.1f;
    [SerializeField, Min(0f)] private float attackDamage = 10f;
    [SerializeField, Min(0.01f)] private float slashWindup = 0.25f;
    [SerializeField, Min(0.05f)] private float attackCooldown = 1.5f;
    [SerializeField, Min(0f)] private float hitStunTime = 0.03f;

    [Header("Drop")]
    [SerializeField, Min(0)] private int coinsPerKill = 10;
    [SerializeField, Min(0)] private int orbsPerKill = 2;
    [SerializeField, Min(0.05f)] private float coinScatter = 0.6f;

    [Header("Visual")]
    [SerializeField] private int sortingOrder = 2;
    [SerializeField, Min(0f)] private float flashTime = 0.07f;
    [SerializeField, Min(0.01f)] private float walkFrameTime = 0.2f;
    [SerializeField, Min(0f)] private float bodyBobAmount = 0.02f;

    private const float BodyLocalY = 0.5f;

    private State state = State.Chase;
    private int health;
    private float stateTimer;
    private float attackTimer;
    private float stunTimer;
    private float flashTimer;
    private float animTimer;
    private int animFrame;
    private float alpha = 1f;
    private bool facingRight = true;
    private bool collisionIgnored;
    private bool lastHitFromGhost;

    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private Transform bodyVisual;
    private SpriteRenderer bodyRenderer;
    private SpriteRenderer shadowRenderer;
    private SpriteRenderer slashRenderer;
    private Coroutine slashRoutine;
    private ArenaManager arena;
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private Collider2D playerCollider;

    /// <summary>Membuat Ghost baru di posisi tertentu (dipakai spawner).</summary>
    public static Ghost Spawn(Vector2 position)
    {
        var go = new GameObject("Ghost");
        go.transform.position = position;
        return go.AddComponent<Ghost>();
    }

    /// <summary>Benar kalau masih hidup (dipakai arwah Valentine).</summary>
    public bool IsAlive => state != State.Dead;

    /// <summary>Ghost bukan boss, jadi boleh diburu arwah.</summary>
    public bool GhostImmune => false;

    public Vector2 GhostPosition => (Vector2)transform.position + new Vector2(0f, 0.45f);

    public void TakeGhostHit(int damage)
    {
        TakeHit(damage, true);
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
        bodyCollider.radius = 0.3f;
        bodyCollider.offset = new Vector2(0f, 0.35f);
        bodyCollider.isTrigger = false;

        // Musuh melewati batu/pilar arena (player tetap terhalang).
        ArenaProps.IgnoreCollisions(bodyCollider);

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
        arena = FindAnyObjectByType<ArenaManager>();
        IgnorePlayerCollision();
    }

    private void BuildVisuals()
    {
        var shadowGo = new GameObject("Shadow");
        shadowGo.transform.SetParent(transform, false);
        shadowGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = GhostArt.Shadow;
        shadowRenderer.sortingOrder = Mathf.Max(0, sortingOrder - 1);
        shadowRenderer.color = new Color(1f, 1f, 1f, 0.9f);

        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(transform, false);
        bodyGo.transform.localPosition = new Vector3(0f, BodyLocalY, 0f);
        bodyVisual = bodyGo.transform;
        bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
        bodyRenderer.sprite = GhostArt.WalkA;
        bodyRenderer.sortingOrder = sortingOrder;

        var slashGo = new GameObject("Slash");
        slashGo.transform.SetParent(transform, false);
        slashGo.transform.localPosition = new Vector3(0.8f, 0.55f, 0f);
        slashRenderer = slashGo.AddComponent<SpriteRenderer>();
        slashRenderer.sprite = GhostArt.Slash;
        slashRenderer.sortingOrder = sortingOrder + 1;
        slashRenderer.enabled = false;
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
            SetAlpha(1f);
            UpdateVisuals(false);
            return;
        }

        Vector2 toPlayer = GetPlayerPoint() - (Vector2)transform.position;
        if (state != State.Vanish && Mathf.Abs(toPlayer.x) > 0.04f) facingRight = toPlayer.x > 0f;

        float distance = toPlayer.magnitude;

        switch (state)
        {
            case State.Vanish:
                stateTimer -= Time.deltaTime;
                SetAlpha(Mathf.MoveTowards(alpha, vanishAlpha, 2.5f * Time.deltaTime));

                if (stateTimer <= 0f)
                {
                    TeleportNearPlayer();
                    state = State.Appear;
                    stateTimer = Mathf.Max(0.05f, fadeInTime);
                }
                break;

            case State.Appear:
                stateTimer -= Time.deltaTime;
                SetAlpha(Mathf.MoveTowards(alpha, 1f, 4f * Time.deltaTime));

                if (stateTimer <= 0f) BeginSlash();
                break;

            case State.Slash:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f) Strike();
                break;

            case State.Recover:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f) state = State.Chase;
                break;

            default: // Chase
                if (stunTimer <= 0f && attackTimer <= 0f && distance <= vanishRange)
                    BeginVanish();
                break;
        }

        UpdateVisuals((state == State.Chase || state == State.Recover) &&
            body.linearVelocity.sqrMagnitude > 0.02f);
    }

    private void FixedUpdate()
    {
        if (state == State.Dead)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        if (!PlayerAlive || stunTimer > 0f)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toPlayer = GetPlayerPoint() - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude < 0.0001f)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 desired = toPlayer.normalized;

        switch (state)
        {
            case State.Vanish:
                // Melayang pelan mendekat sambil transparan.
                body.linearVelocity = desired * vanishDriftSpeed;
                break;

            case State.Appear:
                body.linearVelocity = Vector2.zero;
                break;

            case State.Slash:
                // Melangkah mendekat selama windup supaya tebasan bisa kena.
                body.linearVelocity = desired * slashApproachSpeed;
                break;

            default:
                body.linearVelocity = desired * moveSpeed;
                break;
        }
    }

    private void BeginVanish()
    {
        state = State.Vanish;
        stateTimer = Mathf.Max(0.05f, vanishTime);
    }

    private void BeginSlash()
    {
        state = State.Slash;
        stateTimer = Mathf.Max(0.01f, slashWindup);
        if (bodyRenderer != null) bodyRenderer.sprite = GhostArt.Attack;
    }

    private void Strike()
    {
        state = State.Recover;
        stateTimer = Mathf.Max(0.05f, attackCooldown);
        attackTimer = Mathf.Max(0.05f, attackCooldown);

        float reach = attackRange + 0.3f;
        if (PlayerAlive && Vector2.Distance(GetPlayerPoint(), (Vector2)transform.position) <= reach)
            playerHealth.TakeHit(attackDamage);

        ShowSlash();
    }

    /// <summary>Cari titik muncul di sekitar player yang tidak menembus batu/dinding.</summary>
    private void TeleportNearPlayer()
    {
        Vector2 playerPoint = GetPlayerPoint();
        Vector2 chosen = playerPoint + Random.insideUnitCircle.normalized *
            Random.Range(appearMinDistance, appearMaxDistance);

        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f * Mathf.Deg2Rad;
            Vector2 candidate = playerPoint + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) *
                Random.Range(appearMinDistance, appearMaxDistance);
            if (arena != null) candidate = arena.Clamp(candidate);

            if (IsFree(candidate, 0.4f))
            {
                chosen = candidate;
                break;
            }
        }

        if (arena != null) chosen = arena.Clamp(chosen);
        transform.position = chosen;

        GameAudio.Play("ghost_teleport");
    }

    private static bool IsFree(Vector2 point, float radius)
    {
        var hits = Physics2D.OverlapCircleAll(point, radius);
        foreach (var hit in hits)
        {
            if (hit == null || hit.isTrigger) continue;
            if (hit.GetComponentInParent<PlayerHealth>() != null) continue;
            if (hit.GetComponentInParent<Ghost>() != null) continue;
            return false;
        }

        return true;
    }

    private void SetAlpha(float value)
    {
        alpha = Mathf.Clamp01(value);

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
    }

    private void UpdateVisuals(bool walking)
    {
        if (bodyRenderer == null || bodyVisual == null) return;

        bodyRenderer.flipX = !facingRight;

        if (flashTimer > 0f)
        {
            bodyRenderer.sprite = GhostArt.Flash;
            return;
        }

        if (state == State.Slash || state == State.Appear)
        {
            bodyRenderer.sprite = GhostArt.Attack;
            float t = state == State.Slash
                ? 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.01f, slashWindup))
                : 0f;
            Color tint = Color.Lerp(Color.white, new Color(1.3f, 0.55f, 0.55f), t);
            tint.a = alpha;
            bodyRenderer.color = tint;

            float offset = facingRight ? 0.1f : -0.1f;
            bodyVisual.localPosition = new Vector3(offset, BodyLocalY, 0f);
            return;
        }

        Color baseColor = Color.white;
        baseColor.a = alpha;
        bodyRenderer.color = baseColor;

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

        bodyRenderer.sprite = animFrame == 0 ? GhostArt.WalkA : GhostArt.WalkB;

        float bob = walking ? Mathf.Abs(Mathf.Sin(Time.time * 6f)) * bodyBobAmount : 0f;
        bodyVisual.localPosition = new Vector3(0f, BodyLocalY + bob, 0f);
    }

    private void ShowSlash()
    {
        if (slashRenderer == null) return;

        if (slashRoutine != null) StopCoroutine(slashRoutine);
        slashRoutine = StartCoroutine(SlashRoutine());
    }

    private IEnumerator SlashRoutine()
    {
        const float duration = 0.15f;

        slashRenderer.enabled = true;
        slashRenderer.flipX = !facingRight;
        slashRenderer.transform.localPosition = new Vector3(facingRight ? 0.8f : -0.8f, 0.55f, 0f);

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);

            Color color = slashRenderer.color;
            color.a = 1f - t;
            slashRenderer.color = color;
            slashRenderer.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.25f, t);

            yield return null;
        }

        slashRenderer.enabled = false;
        slashRoutine = null;
    }

    /// <summary>Dipanggil peluru saat mengenai Ghost.</summary>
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
        stunTimer = Mathf.Max(stunTimer, hitStunTime);
    }

    /// <summary>Renderer tubuh untuk tint merah efek bakar Scarlett.</summary>
    public SpriteRenderer BurnRenderer => bodyRenderer;

    /// <summary>
    /// Damage bakar dari gelombang api Scarlett: kurangi HP tanpa flash/stun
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

        GameAudio.Play("enemy_die", 1.25f);

        if (bodyCollider != null) bodyCollider.enabled = false;
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
        }
        if (slashRenderer != null) slashRenderer.enabled = false;
        if (slashRoutine != null)
        {
            StopCoroutine(slashRoutine);
            slashRoutine = null;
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
            XpOrb.Spawn(transform.position + offset + new Vector3(0f, 0.25f, 0f), 1);
        }
    }

    private void SpawnCoins()
    {
        int count = Mathf.Max(0, coinsPerKill);
        if (count == 0) return;

        Vector3 origin = transform.position + new Vector3(0f, 0.25f, 0f);
        float scatter = Mathf.Max(0.05f, coinScatter);

        for (int i = 0; i < count; i++)
        {
            Vector3 offset = Random.insideUnitCircle * scatter;
            CoinPickup.Spawn(origin + offset, 1);
        }
    }

    private IEnumerator DeathRoutine()
    {
        const float duration = 0.25f;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);

            SetAlpha(1f - t);
            transform.localScale = new Vector3(1f + t * 0.2f, Mathf.Max(0.2f, 1f - t * 0.6f), 1f);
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
