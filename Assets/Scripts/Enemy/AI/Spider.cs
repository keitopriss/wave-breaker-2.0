using System.Collections;
using UnityEngine;

/// <summary>
/// Spider: musuh merangkak yang mengejar player dan memutari batu/pilar
/// yang menghalangi, lalu mencakar dari jarak dekat (damage 10).
/// Mati setelah 3 tembakan pistol. Sprite dan shadow dibuat prosedural oleh
/// <see cref="SpiderArt"/>.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CircleCollider2D))]
public class Spider : MonoBehaviour, IDamageable, IGhostTarget, IBurnable
{
    private enum State
    {
        Chase,
        Windup,
        ChargeWindup,
        Charging,
        ChargeRecover,
        Dead
    }

    [Header("Statistik")]
    [SerializeField, Min(1)] private int maxHealth = 3;
    [SerializeField, Min(0f)] private float moveSpeed = 2.5f;

    [Header("Serangan Cakar")]
    [SerializeField, Min(0.1f)] private float attackRange = 1.05f;
    [SerializeField, Min(0f)] private float attackDamage = 10f;
    [SerializeField, Min(0.01f)] private float windupTime = 0.3f;
    [SerializeField, Min(0.05f)] private float attackCooldown = 1.4f;
    [SerializeField, Min(0f)] private float hitStunTime = 0.06f;

    [Header("Drop Koin")]
    [SerializeField, Min(0)] private int coinsPerKill = 5;
    [SerializeField, Min(0.05f)] private float coinScatter = 0.5f;

    [Header("Hindari Rintangan")]
    [SerializeField, Min(0.2f)] private float avoidFeelerLength = 1.2f;
    [SerializeField, Range(20f, 80f)] private float avoidSideAngle = 55f;
    [SerializeField, Min(0f)] private float avoidHoldTime = 0.5f;
    [SerializeField, Range(45f, 90f)] private float dodgeAngle = 90f;
    [SerializeField, Min(0.05f)] private float stuckTime = 0.35f;
    [SerializeField, Min(0.05f)] private float dodgeTime = 0.6f;

    [Header("Visual")]
    [SerializeField] private int sortingOrder = 2;
    [SerializeField, Min(0f)] private float flashTime = 0.07f;
    [SerializeField, Min(0.01f)] private float walkFrameTime = 0.18f;
    [SerializeField, Min(0f)] private float bodyBobAmount = 0.015f;

    private const float BodyLocalY = 0.4375f;
    private const float ProbeRadius = 0.22f;
    private const float ProbeHeight = 0.15f;

    // Serangan charge/lunge khusus mini boss. Kecepatan & damage dibuat di
    // bawah cakar biasa (18) supaya charge lebih ke tekanan posisi, bukan
    // hukuman damage yang lebih besar.
    private const float MiniChargeCooldown = 6f;
    private const float MiniChargeWindup = 0.45f;
    private const float MiniChargeDuration = 0.5f;
    private const float MiniChargeRecover = 0.55f;
    private const float MiniChargeSpeed = 8.5f;
    private const float MiniChargeMinDistance = 2.6f;
    private const float MiniChargeMaxDistance = 9f;
    private const float MiniChargeDamage = 14f;
    private const float MiniChargeHitRadius = 1.2f;
    private static readonly Color MiniChargeTelegraphColor = new Color(1f, 0.9f, 0.5f, 1f);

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

    // Mode boss (dikonfigurasi setelah Awake lewat ConfigureBoss).
    private bool bossMode;
    private bool miniBoss;
    private bool rageApplied;
    private float bodyScale = 1f;
    private float bodyBaseY = BodyLocalY;
    private float probeRadius = ProbeRadius;
    private Color baseBodyColor = Color.white;
    private float chargeCooldownTimer;
    private float chargeTimer;
    private Vector2 chargeDir = Vector2.right;
    private bool chargeHit;
    private bool chargeBlocked;

    // Hindari rintangan
    private readonly RaycastHit2D[] probeHits = new RaycastHit2D[8];
    private ContactFilter2D probeFilter;
    private Vector2 contactNormal;
    private bool hasContactNormal;
    private int avoidSign;
    private int dodgeSign;
    private float avoidSideTimer;
    private float dodgeTimer;
    private float stuckTimer;

    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private Transform bodyVisual;
    private SpriteRenderer bodyRenderer;
    private SpriteRenderer shadowRenderer;
    private SpriteRenderer slashRenderer;
    private Coroutine slashRoutine;
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private Collider2D playerCollider;

    /// <summary>Membuat Spider baru di posisi tertentu (dipakai spawner).</summary>
    public static Spider Spawn(Vector2 position)
    {
        var go = new GameObject("Spider");
        go.transform.position = position;
        return go.AddComponent<Spider>();
    }

    /// <summary>Membuat boss/mini boss di posisi tertentu.</summary>
    public static Spider SpawnBoss(Vector2 position, bool mini)
    {
        var go = new GameObject(mini ? "MiniBoss" : "Boss");
        go.transform.position = position;

        var boss = go.AddComponent<Spider>();
        boss.ConfigureBoss(mini);
        return boss;
    }

    /// <summary>Apakah ini boss (bukan spider biasa).</summary>
    public bool IsBoss => bossMode;

    /// <summary>Benar kalau masih hidup (dipakai arwah Valentine).</summary>
    public bool IsAlive => state != State.Dead;

    /// <summary>Boss tidak boleh dibunuh satu hit oleh arwah.</summary>
    public bool GhostImmune => bossMode;

    public Vector2 GhostPosition => (Vector2)transform.position + new Vector2(0f, 0.35f * bodyScale);

    public void TakeGhostHit(int damage)
    {
        // Jaga-jaga: boss tidak boleh diserang arwah walau sempat jadi target.
        if (bossMode) return;
        TakeHit(damage, true);
    }

    public bool IsMiniBoss => miniBoss;

    /// <summary>Mini boss sedang mengamuk (HP di bawah 40%).</summary>
    public bool IsEnraged => rageApplied;

    public bool IsDead => state == State.Dead;

    /// <summary>
    /// Aktifkan rage sekali saat HP mini boss turun ke 40%: lebih cepat,
    /// cooldown lebih pendek, dan warna tubuh makin merah.
    /// </summary>
    private void CheckRage()
    {
        if (!bossMode || !miniBoss || rageApplied) return;
        if (health > maxHealth * 0.4f) return;

        rageApplied = true;
        moveSpeed *= 1.70f;
        attackCooldown *= 0.75f;

        baseBodyColor = new Color(1f, 0.32f, 0.3f, 1f);
        if (bodyRenderer != null)
            bodyRenderer.color = baseBodyColor;
    }

    public int CurrentHealth => health;

    public int MaxHealth => Mathf.Max(1, maxHealth);

    /// <summary>Nama panggilan boss (dipakai warning dan HUD).</summary>
    public string BossName => miniBoss ? "VEKTRA" : "RATU RACUN";

    /// <summary>Judul lengkap untuk nama di atas bar HP boss.</summary>
    public string BossTitle => miniBoss ? "MINI BOS " + BossName : "BOS " + BossName;

    /// <summary>Teks peringatan saat boss muncul di fase 5 / fase 10.</summary>
    public string BossWarningText => miniBoss
        ? BossTitle + " MUNCUL"
        : "BOS TERAKHIR " + BossName + " MUNCUL";

    /// <summary>Dipanggil sekali saat boss mati (dipakai BossSpawner/BossHud).</summary>
    public event System.Action<Spider> BossDied;

    /// <summary>Ubah spider ini menjadi boss dengan statistik dan ukuran berbeda.</summary>
    public void ConfigureBoss(bool mini)
    {
        bossMode = true;
        miniBoss = mini;

        // Mini boss fase 5: lebih agresif dari sebelumnya, tetapi tetap di
        // bawah boss terakhir (HP/damage cakar/proyektil lebih rendah).
        maxHealth = mini ? 85 : 100;
        health = maxHealth;
        moveSpeed = mini ? 2.05f : 1.7f;
        attackDamage = mini ? 18f : 20f;
        attackRange = 1.5f;
        windupTime = mini ? 0.40f : 0.45f;
        attackCooldown = mini ? 1.25f : 1.5f;
        hitStunTime = 0.04f;
        coinsPerKill = mini ? 35 : 60;
        coinScatter = mini ? 0.9f : 1.3f;
        rageApplied = false;
        chargeCooldownTimer = mini ? 2.5f : 0f;
        chargeTimer = 0f;
        chargeHit = false;
        chargeBlocked = false;

        bodyScale = mini ? 1.4f : 1.55f;
        bodyBaseY = BodyLocalY * bodyScale;
        probeRadius = ProbeRadius * bodyScale;

        if (bodyCollider != null)
        {
            bodyCollider.radius = 0.34f * bodyScale;
            bodyCollider.offset = new Vector2(0f, 0.35f * bodyScale);
        }

        if (bodyVisual != null)
        {
            bodyVisual.localScale = Vector3.one * bodyScale;
            bodyVisual.localPosition = new Vector3(0f, bodyBaseY, 0f);
        }

        if (shadowRenderer != null)
        {
            shadowRenderer.transform.localScale = new Vector3(bodyScale, bodyScale * 0.8f, 1f);
            shadowRenderer.transform.localPosition = new Vector3(0f, 0.06f * bodyScale, 0f);
        }

        if (slashRenderer != null)
        {
            slashRenderer.transform.localScale = Vector3.one * bodyScale;
            slashRenderer.transform.localPosition = new Vector3(0.9f * bodyScale, 0.55f * bodyScale, 0f);
        }

        baseBodyColor = mini
            ? new Color(0.9f, 0.62f, 0.95f, 1f)
            : new Color(1f, 0.48f, 0.4f, 1f);
        if (bodyRenderer != null)
            bodyRenderer.color = baseBodyColor;

        var ranged = gameObject.AddComponent<BossRangedAttack>();
        ranged.Configure(this, mini);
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
        bodyCollider.radius = 0.34f;
        bodyCollider.offset = new Vector2(0f, 0.35f);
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
        shadowRenderer.sprite = SpiderArt.Shadow;
        shadowRenderer.sortingOrder = Mathf.Max(0, sortingOrder - 1);
        shadowRenderer.color = new Color(1f, 1f, 1f, 0.9f);

        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(transform, false);
        bodyGo.transform.localPosition = new Vector3(0f, BodyLocalY, 0f);
        bodyVisual = bodyGo.transform;
        bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
        bodyRenderer.sprite = SpiderArt.WalkA;
        bodyRenderer.sortingOrder = sortingOrder;

        var slashGo = new GameObject("Slash");
        slashGo.transform.SetParent(transform, false);
        slashGo.transform.localPosition = new Vector3(0.9f, 0.55f, 0f);
        slashRenderer = slashGo.AddComponent<SpriteRenderer>();
        slashRenderer.sprite = SpiderArt.Slash;
        slashRenderer.sortingOrder = sortingOrder + 1;
        slashRenderer.enabled = false;
    }

    private void Update()
    {
        if (state == State.Dead) return;

        CachePlayer();

        if (flashTimer > 0f) flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
        if (stunTimer > 0f) stunTimer = Mathf.Max(0f, stunTimer - Time.deltaTime);
        if (attackTimer > 0f) attackTimer = Mathf.Max(0f, attackTimer - Time.deltaTime);
        if (chargeCooldownTimer > 0f) chargeCooldownTimer = Mathf.Max(0f, chargeCooldownTimer - Time.deltaTime);

        if (!PlayerAlive)
        {
            ResetChargeState();
            state = State.Chase;
            UpdateVisuals(false);
            return;
        }

        Vector2 toPlayer = GetPlayerPoint() - GetCenter();
        if (state == State.Chase && Mathf.Abs(toPlayer.x) > 0.04f) facingRight = toPlayer.x > 0f;

        float distance = toPlayer.magnitude;

        if (state == State.Windup)
        {
            windupTimer -= Time.deltaTime;
            if (windupTimer <= 0f) Strike();
        }
        else if (state == State.ChargeWindup)
        {
            chargeTimer -= Time.deltaTime;
            if (chargeTimer <= 0f) BeginCharge();
        }
        else if (state == State.Charging)
        {
            chargeTimer -= Time.deltaTime;
            if (!chargeHit && distance <= MiniChargeHitRadius)
            {
                chargeHit = true;
                if (playerHealth != null) playerHealth.TakeHit(MiniChargeDamage);
                EndCharge();
            }
            else if (chargeBlocked || chargeTimer <= 0f)
            {
                EndCharge();
            }
        }
        else if (state == State.ChargeRecover)
        {
            chargeTimer -= Time.deltaTime;
            if (chargeTimer <= 0f)
            {
                state = State.Chase;
                // Beri jeda singkat sebelum cakar bisa dipakai supaya recovery terasa.
                attackTimer = Mathf.Max(attackTimer, 0.25f);
                if (bodyRenderer != null) bodyRenderer.color = baseBodyColor;
            }
        }
        else if (attackTimer <= 0f && stunTimer <= 0f)
        {
            if (distance <= attackRange)
            {
                BeginWindup();
            }
            else if (miniBoss && chargeCooldownTimer <= 0f &&
                     distance >= MiniChargeMinDistance && distance <= MiniChargeMaxDistance)
            {
                BeginChargeWindup();
            }
        }

        UpdateVisuals(state == State.Chase && body.linearVelocity.sqrMagnitude > 0.02f);
    }

    private void BeginChargeWindup()
    {
        state = State.ChargeWindup;
        chargeTimer = MiniChargeWindup;
        chargeHit = false;
        chargeBlocked = false;

        // Arah dikunci saat windup dimulai supaya player punya waktu menghindar.
        Vector2 toPlayer = GetPlayerPoint() - GetCenter();
        chargeDir = toPlayer.sqrMagnitude > 0.0001f
            ? toPlayer.normalized
            : (facingRight ? Vector2.right : Vector2.left);
        if (Mathf.Abs(chargeDir.x) > 0.04f) facingRight = chargeDir.x > 0f;

        if (body != null) body.linearVelocity = Vector2.zero;
        if (bodyRenderer != null) bodyRenderer.sprite = SpiderArt.Attack;
    }

    private void BeginCharge()
    {
        state = State.Charging;
        chargeTimer = MiniChargeDuration;
        chargeBlocked = false;
        if (bodyRenderer != null) bodyRenderer.color = baseBodyColor;
    }

    private void EndCharge()
    {
        state = State.ChargeRecover;
        chargeTimer = MiniChargeRecover;
        chargeCooldownTimer = MiniChargeCooldown;
        chargeBlocked = false;
        if (body != null) body.linearVelocity = Vector2.zero;
        if (bodyRenderer != null) bodyRenderer.color = baseBodyColor;
    }

    private void ResetChargeState()
    {
        chargeHit = false;
        chargeBlocked = false;
        chargeTimer = 0f;
        if (bodyRenderer != null && bossMode) bodyRenderer.color = baseBodyColor;
    }

    private void FixedUpdate()
    {
        if (state == State.Dead)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        if (state == State.ChargeWindup || state == State.ChargeRecover)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        if (state == State.Charging)
        {
            // Charge tidak bisa dihentikan stun kecil, tetapi berhenti kalau
            // ada batu/pilar/dinding tepat di depan supaya tidak nyangkut.
            Vector2 probeOrigin = (Vector2)transform.position + new Vector2(0f, ProbeHeight * bodyScale);
            if (StaticHit(probeOrigin, chargeDir, 0.9f * bodyScale, probeRadius, out _))
            {
                chargeBlocked = true;
                body.linearVelocity = Vector2.zero;
                return;
            }

            body.linearVelocity = chargeDir * MiniChargeSpeed;
            return;
        }

        if (!PlayerAlive || state == State.Windup || stunTimer > 0f)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        float distance = Vector2.Distance(GetPlayerPoint(), GetCenter());
        if (distance <= attackRange * 0.88f)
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
        float actualSpeed = body.linearVelocity.magnitude;
        Vector2 steer = ComputeSteer(desired);

        // Penyelamat: sudah mendorong ke depan tapi badan hampir tidak bergerak
        // (terjepit batu + dinding / sudut). Keluar menyamping sebentar.
        if (dodgeTimer <= 0f && steer.sqrMagnitude > 0.04f && actualSpeed < moveSpeed * 0.3f)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer >= stuckTime)
            {
                stuckTimer = 0f;
                steer = StartDodge(desired);
            }
        }
        else
        {
            stuckTimer = 0f;
        }

        body.linearVelocity = steer * moveSpeed;
    }

    /// <summary>
    /// Arah gerak akhir: lurus ke player kalau bersih, memutar ke sisi yang lega
    /// kalau ada batu/pilar/dinding di depan, dan menyusuri permukaan kalau badan
    /// masih menyeret penghalang.
    /// </summary>
    private Vector2 ComputeSteer(Vector2 desired)
    {
        if (desired.sqrMagnitude < 0.0001f) return Vector2.zero;
        desired.Normalize();

        Vector2 origin = (Vector2)transform.position + new Vector2(0f, ProbeHeight);
        if (avoidSideTimer > 0f) avoidSideTimer = Mathf.Max(0f, avoidSideTimer - Time.fixedDeltaTime);

        // 1) Sedang dodge: keluar dari jepitan secara tegas.
        if (dodgeTimer > 0f)
        {
            dodgeTimer = Mathf.Max(0f, dodgeTimer - Time.fixedDeltaTime);
            hasContactNormal = false;
            Vector2 dodge = Rotate(desired, dodgeSign * dodgeAngle);
            return (dodge * 0.85f + desired * 0.15f).normalized;
        }

        Vector2 leftDir = Rotate(desired, avoidSideAngle);
        Vector2 rightDir = Rotate(desired, -avoidSideAngle);

        bool frontBlocked = StaticHit(origin, desired, avoidFeelerLength, probeRadius, out RaycastHit2D frontHit);
        float leftFree = FreeDistance(origin, leftDir, avoidFeelerLength, probeRadius);
        float rightFree = FreeDistance(origin, rightDir, avoidFeelerLength, probeRadius);

        int preferredSign = leftFree >= rightFree ? 1 : -1;

        if (frontBlocked)
        {
            // Komit ke satu sisi supaya tidak goyang bolak-balik di sudut batu,
            // tapi pindah sisi kalau sisi yang dikomit ternyata buntu.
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
                    // Menabrak lurus / sudah menempel: belok penuh ke sisi pilihan.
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

        // 2) Depan kosong tapi badan masih menempel penghalang: susuri permukaannya.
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

    /// <summary>Dodge darurat ke sisi yang paling lega dan mengunci arahnya sebentar.</summary>
    private Vector2 StartDodge(Vector2 desired)
    {
        Vector2 origin = (Vector2)transform.position + new Vector2(0f, ProbeHeight);
        float probeDistance = avoidFeelerLength * 1.2f;
        float left = FreeDistance(origin, Rotate(desired, dodgeAngle), probeDistance, probeRadius);
        float right = FreeDistance(origin, Rotate(desired, -dodgeAngle), probeDistance, probeRadius);

        int sign = left >= right ? 1 : -1;
        if (Mathf.Abs(left - right) < 0.1f && avoidSign != 0) sign = -avoidSign;

        dodgeSign = sign;
        avoidSign = sign;
        avoidSideTimer = Mathf.Max(0.01f, avoidHoldTime);
        dodgeTimer = Mathf.Max(0.1f, dodgeTime);

        Vector2 dodge = Rotate(desired, sign * dodgeAngle);
        return (dodge * 0.85f + desired * 0.15f).normalized;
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
            if (hit.collider.attachedRigidbody != null) continue; // player / spider lain / peluru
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

    private void BeginWindup()
    {
        state = State.Windup;
        windupTimer = Mathf.Max(0.01f, windupTime);
        body.linearVelocity = Vector2.zero;
        if (bodyRenderer != null) bodyRenderer.sprite = SpiderArt.Attack;
    }

    private void Strike()
    {
        state = State.Chase;
        attackTimer = Mathf.Max(0.05f, attackCooldown);

        float reach = attackRange + 0.3f;
        if (PlayerAlive && Vector2.Distance(GetPlayerPoint(), GetCenter()) <= reach)
            playerHealth.TakeHit(attackDamage);

        ShowSlash();
    }

    private void UpdateVisuals(bool walking)
    {
        if (bodyRenderer == null || bodyVisual == null) return;

        bodyRenderer.flipX = !facingRight;

        if (flashTimer > 0f)
        {
            bodyRenderer.sprite = SpiderArt.Flash;
            return;
        }

        if (state == State.ChargeWindup)
        {
            // Telegraph: tubuh berkedip terang dan agak mundur sebelum meluncur.
            bodyRenderer.sprite = SpiderArt.Attack;
            float pulse = Mathf.PingPong(Time.time * 10f, 1f);
            bodyRenderer.color = Color.Lerp(baseBodyColor, MiniChargeTelegraphColor, pulse);
            float offset = facingRight ? -0.14f * bodyScale : 0.14f * bodyScale;
            bodyVisual.localPosition = new Vector3(offset, bodyBaseY, 0f);
            return;
        }

        if (state == State.Charging)
        {
            bodyRenderer.color = baseBodyColor;
            bodyRenderer.sprite = SpiderArt.Attack;
            bodyVisual.localPosition = new Vector3(0f, bodyBaseY, 0f);
            return;
        }

        if (state == State.ChargeRecover)
        {
            bodyRenderer.color = baseBodyColor;
            bodyRenderer.sprite = SpiderArt.WalkA;
            bodyVisual.localPosition = new Vector3(0f, bodyBaseY, 0f);
            return;
        }

        if (state == State.Windup)
        {
            bodyRenderer.sprite = SpiderArt.Attack;
            float offset = facingRight ? 0.16f * bodyScale : -0.16f * bodyScale;
            bodyVisual.localPosition = new Vector3(offset, bodyBaseY, 0f);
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

        bodyRenderer.sprite = animFrame == 0 ? SpiderArt.WalkA : SpiderArt.WalkB;

        float bob = walking ? Mathf.Abs(Mathf.Sin(Time.time * 9f)) * bodyBobAmount : 0f;
        bodyVisual.localPosition = new Vector3(0f, bodyBaseY + bob, 0f);
    }

    private void ShowSlash()
    {
        if (slashRenderer == null) return;

        if (slashRoutine != null) StopCoroutine(slashRoutine);
        slashRoutine = StartCoroutine(SlashRoutine());
    }

    private IEnumerator SlashRoutine()
    {
        const float duration = 0.14f;

        slashRenderer.enabled = true;
        slashRenderer.flipX = !facingRight;
        slashRenderer.transform.localPosition = new Vector3(
            facingRight ? 0.9f * bodyScale : -0.9f * bodyScale,
            0.55f * bodyScale,
            0f);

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

    /// <summary>Dipanggil peluru saat mengenai spider.</summary>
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
        CheckRage();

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
        CheckRage();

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

        GameAudio.Play(bossMode ? "boss_die" : "enemy_die");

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

        RunProgress.NotifyKill(transform.position, lastHitFromGhost, bossMode);
        SpawnOrbs();
        SpawnCoins();

        if (bossMode) BossDied?.Invoke(this);

        StartCoroutine(DeathRoutine());
    }

    private void SpawnOrbs()
    {
        int count = bossMode ? (miniBoss ? 8 : 16) : 2;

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

        // Koin boss langsung masuk dompet: setelah boss terakhir mati layar
        // MENANG langsung tampil, jadi pickup tidak akan sempat diambil.
        if (bossMode)
        {
            var wallet = CoinWallet.Instance;
            if (wallet != null) wallet.Add(count);
            return;
        }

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

    private Vector2 GetCenter()
    {
        // Posisi logis spider (kaki). Jarak serang dihitung dari sini
        // ke posisi player, bukan ke bounds collider yang offset.
        return transform.position;
    }

    private Vector2 GetPlayerPoint()
    {
        // Titik kaki player: collider-nya memang dipasang di kaki.
        // Dengan begitu jarak dihitung kaki-ke-kaki, sama seperti spider.
        if (playerCollider != null) return playerCollider.bounds.center;
        if (playerTransform != null) return (Vector2)playerTransform.position + new Vector2(0f, -0.62f);
        return GetCenter();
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

        // Jangan saling mendorong secara fisik; jarak serang diatur oleh AI.
        Physics2D.IgnoreCollision(playerCollider, bodyCollider, true);
        collisionIgnored = true;
    }
}
