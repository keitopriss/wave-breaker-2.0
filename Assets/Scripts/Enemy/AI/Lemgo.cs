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
public class Lemgo : MonoBehaviour, IDamageable, IGhostTarget, IBurnable
{
    private enum State
    {
        Chase,
        Windup,
        Charge,
        Slam,
        Recover,
        Dead
    }

    [Header("Statistik")]
    [SerializeField, Min(1)] private int maxHealth = 45;
    [SerializeField, Min(0f)] private float moveSpeed = 1.4f;

    [Header("Serudukan (Charge)")]
    [SerializeField, Min(0.5f)] private float attackRange = 5.5f;
    [SerializeField, Min(0f)] private float attackDamage = 5f;
    [SerializeField, Min(0.01f)] private float windupTime = 1f;
    [SerializeField, Min(0.05f)] private float chargeSpeed = 8.5f;
    [SerializeField, Min(0.05f)] private float chargeMaxDistance = 4.5f;
    [SerializeField, Min(0.05f)] private float chargeMaxTime = 0.7f;
    // Jeda animasi setelah menyeruduk/hentak; bukan cooldown skill.
    [SerializeField, Min(0.05f)] private float recoverTime = 1.5f;
    // Cooldown serudukan sendiri, berjalan terpisah dari cooldown hentak.
    [SerializeField, Min(0f)] private float chargeCooldownTime = 5f;
    [SerializeField, Min(0f)] private float knockbackForce = 6f;
    [SerializeField, Min(0.05f)] private float knockbackDuration = 0.22f;
    [SerializeField, Min(0f)] private float hitStunTime = 0.02f;

    [Header("Hentak Bumi (serangan ke-2)")]
    // Cooldown hentak berjalan sendiri, tidak menunggu cooldown serudukan
    // (dan sebaliknya). Prioritas jarak: hentak di dekat, serudukan di jauh.
    [SerializeField, Min(0.5f)] private float slamTriggerRange = 2.6f;
    [SerializeField, Min(0.5f)] private float chargeMinRange = 2.8f;
    [SerializeField, Min(0f)] private float slamCooldownTime = 3f;
    [SerializeField, Min(0.5f)] private float slamRadius = 3f;
    [SerializeField, Min(1)] private int slamRepeatCount = 2;
    // Sedikit di atas i-frame player (0,6 detik) supaya hentakan kedua ikut kena.
    [SerializeField, Min(0.05f)] private float slamRepeatDelay = 0.65f;

    [Header("Drop")]
    [SerializeField, Min(0)] private int coinsPerKill = 20;
    [SerializeField, Min(0)] private int orbsPerKill = 3;
    [SerializeField, Min(0.05f)] private float coinScatter = 0.9f;

    [Header("Hindari Rintangan")]
    [SerializeField, Min(0.2f)] private float avoidFeelerLength = 1.3f;
    [SerializeField, Range(20f, 80f)] private float avoidSideAngle = 55f;
    [SerializeField, Min(0f)] private float avoidHoldTime = 0.5f;
    [SerializeField, Range(45f, 90f)] private float dodgeAngle = 90f;
    [SerializeField, Min(0.05f)] private float stuckTime = 0.35f;
    [SerializeField, Min(0.05f)] private float dodgeTime = 0.6f;

    [Header("Visual")]
    [SerializeField] private int sortingOrder = 3;
    [SerializeField, Min(0f)] private float flashTime = 0.07f;
    [SerializeField, Min(0.01f)] private float walkFrameTime = 0.3f;
    [SerializeField, Min(0f)] private float bodyBobAmount = 0.02f;

    private const float BodyLocalY = 0.55f;
    private const float BodyScale = 1.9f;

    private State state = State.Chase;
    private int health;
    private float windupTimer;
    private float chargeTimer;
    private float chargeTravelled;
    private float recoverTimer;
    private float stunTimer;
    private float flashTimer;
    private float animTimer;
    private int animFrame;
    private bool facingRight = true;
    private bool collisionIgnored;
    private bool lastHitFromGhost;
    private bool chargeHitPlayer;
    private Vector2 chargeDirection = Vector2.right;
    private Vector3 lastChargePosition;
    private int stuckFrames;
    private int slamBurstsLeft;
    private float slamTimer;
    // Cooldown kedua skill, berjalan independen satu sama lain.
    private float slamCooldownTimer;
    private float chargeCooldownTimer;

    // Radius deteksi serudukan: badan Lemgo besar, jadi sedikit lebih lebar
    // dari jarak kaki ke kaki saja.
    private const float ChargeHitRadius = 1.1f;
    private const float RecoverMoveFactor = 0.6f;

    private readonly RaycastHit2D[] probeHits = new RaycastHit2D[8];
    private ContactFilter2D probeFilter;

    // Hindari rintangan (pola sama seperti Spider)
    private Vector2 contactNormal;
    private bool hasContactNormal;
    private int avoidSign;
    private int dodgeSign;
    private float avoidSideTimer;
    private float dodgeTimer;
    private float avoidStuckTimer;

    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private Transform bodyVisual;
    private SpriteRenderer bodyRenderer;
    private SpriteRenderer shadowRenderer;
    private SpriteRenderer slamRenderer;
    private SpriteRenderer warnRenderer;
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

        // Penanda merah jalur serudukan (tampil saat ancang-ancang).
        var warnGo = new GameObject("ChargeWarning");
        warnGo.transform.SetParent(transform, false);
        warnRenderer = warnGo.AddComponent<SpriteRenderer>();
        warnRenderer.sprite = LemgoArt.Warning;
        warnRenderer.sortingOrder = sortingOrder - 2;
        warnRenderer.color = new Color(1f, 1f, 1f, 0f);
        warnRenderer.enabled = false;
    }

    private bool PlayerAlive => playerHealth != null && !playerHealth.IsDead;

    private void Update()
    {
        if (state == State.Dead) return;

        CachePlayer();

        if (flashTimer > 0f) flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
        if (stunTimer > 0f) stunTimer = Mathf.Max(0f, stunTimer - Time.deltaTime);

        // Cooldown kedua skill berjalan terus di state apa pun, supaya
        // hentak tidak menunggu cooldown serudukan dan sebaliknya.
        if (slamCooldownTimer > 0f) slamCooldownTimer = Mathf.Max(0f, slamCooldownTimer - Time.deltaTime);
        if (chargeCooldownTimer > 0f) chargeCooldownTimer = Mathf.Max(0f, chargeCooldownTimer - Time.deltaTime);

        if (!PlayerAlive)
        {
            state = State.Chase;
            HideWarning();
            UpdateVisuals(false);
            return;
        }

        Vector2 toPlayer = GetPlayerPoint() - (Vector2)transform.position;
        if (state != State.Charge && Mathf.Abs(toPlayer.x) > 0.04f) facingRight = toPlayer.x > 0f;

        float distance = toPlayer.magnitude;

        switch (state)
        {
            case State.Windup:
                windupTimer -= Time.deltaTime;
                UpdateWarning(toPlayer, 1f - Mathf.Clamp01(windupTimer / Mathf.Max(0.01f, windupTime)));
                if (windupTimer <= 0f) BeginCharge(toPlayer);
                break;

            case State.Charge:
                chargeTimer -= Time.deltaTime;
                chargeTravelled += body.linearVelocity.magnitude * Time.deltaTime;

                // Deteksi kena kontinu: jarak titik player ke segmen pergerakan
                // frame sebelumnya -> sekarang, supaya serudukan cepat tidak
                // melewati player di antara dua frame.
                if (!chargeHitPlayer && SegmentDistanceToPlayer(lastChargePosition, transform.position) <= ChargeHitRadius)
                    HitPlayerDuringCharge();

                lastChargePosition = transform.position;

                // "Tertahan" = kecepatan badan jatuh karena menabrak batu/dinding.
                bool stuck = body.linearVelocity.magnitude < chargeSpeed * 0.35f;
                stuckFrames = stuck ? stuckFrames + 1 : 0;

                bool blocked = chargeTimer <= 0f || chargeTravelled >= chargeMaxDistance ||
                    stuckFrames >= 2;
                if (blocked) EndCharge();
                break;

            case State.Slam:
                // Hentakan beruntun: hantaman kedua menyusul setelah jeda pendek.
                slamTimer -= Time.deltaTime;
                if (slamTimer <= 0f)
                {
                    slamBurstsLeft--;

                    if (slamBurstsLeft > 0)
                    {
                        DoSlamHit();
                        slamTimer = Mathf.Max(0.05f, slamRepeatDelay);
                    }
                    else
                    {
                        state = State.Recover;
                        recoverTimer = Mathf.Max(0.05f, recoverTime);
                        body.linearVelocity = Vector2.zero;
                    }
                }
                break;

            case State.Recover:
                recoverTimer -= Time.deltaTime;

                // Skill yang sudah siap boleh memutus recover sejak frame
                // pertama: cooldown tiap skill tidak menunggu skill lain.
                TryBeginAttack(distance, toPlayer);

                if (state == State.Recover && recoverTimer <= 0f) state = State.Chase;
                break;

            default:
                TryBeginAttack(distance, toPlayer);
                break;
        }

        UpdateVisuals((state == State.Chase || state == State.Recover) &&
            body.linearVelocity.sqrMagnitude > 0.02f);
    }

    /// <summary>Jarak titik player ke segmen garis pergerakan Lemgo.</summary>
    private float SegmentDistanceToPlayer(Vector2 from, Vector2 to)
    {
        Vector2 point = GetPlayerPoint();
        Vector2 segment = to - from;
        float lengthSquared = segment.sqrMagnitude;

        if (lengthSquared < 0.0001f) return Vector2.Distance(point, to);

        float t = Mathf.Clamp01(Vector2.Dot(point - from, segment) / lengthSquared);
        Vector2 closest = from + segment * t;
        return Vector2.Distance(point, closest);
    }

    private void FixedUpdate()
    {
        if (state == State.Dead)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        if (state == State.Charge)
        {
            body.linearVelocity = chargeDirection * chargeSpeed;
            return;
        }

        // Selama jeda (Recover) Lemgo tetap berjalan mengejar, hanya lebih lambat.
        bool canMove = state == State.Chase || state == State.Recover;
        if (!PlayerAlive || !canMove || stunTimer > 0f)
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

        // Saat jeda tetap mendekat. Saat chase, berhenti hanya ketika sudah
        // masuk jangkauan hentak bumi (bukan jangkauan serudukan), supaya
        // hentak benar-benar bisa terpicu.
        if (state == State.Chase && toPlayer.magnitude <= slamTriggerRange * 0.85f)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 desired = toPlayer.normalized;
        Vector2 steer = ComputeSteer(desired);
        float speed = moveSpeed * (state == State.Recover ? RecoverMoveFactor : 1f);

        // Penyelamat: sudah mendorong ke depan tapi badan hampir tidak bergerak
        // (terjepit batu + dinding / sudut). Keluar menyamping sebentar.
        if (dodgeTimer <= 0f && steer.sqrMagnitude > 0.04f &&
            body.linearVelocity.magnitude < speed * 0.3f)
        {
            avoidStuckTimer += Time.fixedDeltaTime;
            if (avoidStuckTimer >= stuckTime)
            {
                avoidStuckTimer = 0f;
                steer = StartDodge(desired);
            }
        }
        else
        {
            avoidStuckTimer = 0f;
        }

        body.linearVelocity = steer * speed;
    }

    /// <summary>
    /// Arah gerak akhir: lurus ke player kalau bersih, memutar ke sisi yang lega
    /// kalau ada batu/pilar/dinding di depan, dan menyusuri permukaan kalau badan
    /// masih menempel penghalang. Pola sama seperti Spider.
    /// </summary>
    private Vector2 ComputeSteer(Vector2 desired)
    {
        if (desired.sqrMagnitude < 0.0001f) return Vector2.zero;
        desired.Normalize();

        Vector2 origin = (Vector2)transform.position + new Vector2(0f, 0.3f * BodyScale);
        float radius = 0.34f * BodyScale;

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

        bool frontBlocked = StaticHit(origin, desired, avoidFeelerLength, radius, out RaycastHit2D frontHit);
        float leftFree = FreeDistance(origin, leftDir, avoidFeelerLength, radius);
        float rightFree = FreeDistance(origin, rightDir, avoidFeelerLength, radius);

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
        Vector2 origin = (Vector2)transform.position + new Vector2(0f, 0.3f * BodyScale);
        float radius = 0.34f * BodyScale;
        float probeDistance = avoidFeelerLength * 1.2f;
        float left = FreeDistance(origin, Rotate(desired, dodgeAngle), probeDistance, radius);
        float right = FreeDistance(origin, Rotate(desired, -dodgeAngle), probeDistance, radius);

        int sign = left >= right ? 1 : -1;
        if (Mathf.Abs(left - right) < 0.1f && avoidSign != 0) sign = -avoidSign;

        dodgeSign = sign;
        avoidSign = sign;
        avoidSideTimer = Mathf.Max(0.01f, avoidHoldTime);
        dodgeTimer = Mathf.Max(0.1f, dodgeTime);

        Vector2 dodge = Rotate(desired, sign * dodgeAngle);
        return (dodge * 0.85f + desired * 0.15f).normalized;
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

    /// <summary>
    /// Pilih skill berdasarkan jarak dan kesiapan cooldown masing-masing.
    /// Hentak bumi diprioritaskan saat dekat; serudukan saat menengah-jauh.
    /// Keduanya boleh dipakai bergantian tanpa menunggu cooldown satunya.
    /// </summary>
    private void TryBeginAttack(float distance, Vector2 toPlayer)
    {
        if (stunTimer > 0f) return;

        if (slamCooldownTimer <= 0f && distance <= slamTriggerRange)
        {
            BeginSlam();
            return;
        }

        if (chargeCooldownTimer <= 0f && distance >= chargeMinRange && distance <= attackRange)
            BeginWindup(toPlayer);
    }

    private void BeginWindup(Vector2 toPlayer)
    {
        state = State.Windup;
        chargeCooldownTimer = Mathf.Max(0f, chargeCooldownTime);
        windupTimer = Mathf.Max(0.01f, windupTime);
        body.linearVelocity = Vector2.zero;
        if (bodyRenderer != null) bodyRenderer.sprite = LemgoArt.Attack;

        UpdateWarning(toPlayer, 0f);
    }

    /// <summary>
    /// Hentak bumi langsung tanpa ancang-ancang saat player hampir menempel:
    /// hantaman pertama langsung, sisanya menyusul beruntun.
    /// </summary>
    private void BeginSlam()
    {
        state = State.Slam;
        slamCooldownTimer = Mathf.Max(0f, slamCooldownTime);
        slamBurstsLeft = Mathf.Max(1, slamRepeatCount);
        body.linearVelocity = Vector2.zero;
        if (bodyRenderer != null) bodyRenderer.sprite = LemgoArt.Attack;

        DoSlamHit();
        slamTimer = Mathf.Max(0.05f, slamRepeatDelay);
    }

    /// <summary>Satu hantaman tanah: damage + terpental radial di dalam radius.</summary>
    private void DoSlamHit()
    {
        ShowSlam();

        // Efek hentak bumi: getar kamera + gelombang & serpihan tanah.
        CameraShake.Shake(0.12f, 0.22f);
        SlamBurst.Spawn(transform.position + new Vector3(0f, 0.15f, 0f), slamRadius);

        Vector2 toPlayer = GetPlayerPoint() - (Vector2)transform.position;
        if (PlayerAlive && toPlayer.magnitude <= slamRadius && playerHealth.TakeHit(attackDamage))
        {
            var movement = playerHealth.GetComponent<PlayerMovement>();
            if (movement != null)
                movement.ApplyKnockback(toPlayer, knockbackForce, knockbackDuration);
        }
    }

    /// <summary>Arah serudukan dikunci di sini supaya player bisa mengelak.</summary>
    private void BeginCharge(Vector2 toPlayer)
    {
        state = State.Charge;
        chargeTimer = Mathf.Max(0.05f, chargeMaxTime);
        chargeTravelled = 0f;
        chargeHitPlayer = false;
        stuckFrames = 0;
        lastChargePosition = transform.position;
        chargeDirection = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.right;

        HideWarning();
    }

    private void EndCharge()
    {
        state = State.Recover;
        recoverTimer = Mathf.Max(0.05f, recoverTime);
        body.linearVelocity = Vector2.zero;
        ShowSlam();
    }

    private void HitPlayerDuringCharge()
    {
        chargeHitPlayer = true;
        if (!PlayerAlive) return;
        if (!playerHealth.TakeHit(attackDamage)) return;

        // Player terpental menjauh dari Lemgo.
        var movement = playerHealth.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            Vector2 away = (Vector2)playerHealth.transform.position - (Vector2)transform.position;
            movement.ApplyKnockback(away, knockbackForce, knockbackDuration);
        }
    }

    /// <summary>Garis merah jalur serudukan; makin pekat menjelang charge.</summary>
    private void UpdateWarning(Vector2 toPlayer, float progress)
    {
        if (warnRenderer == null) return;

        Vector2 dir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.right;
        float distance = Mathf.Min(Mathf.Max(1f, toPlayer.magnitude), chargeMaxDistance);

        // Sprite selebar WarningWidth piksel; skala X = panjang jalur / lebar sprite.
        float spriteWidth = LemgoArt.WarningWidth / LemgoArt.PixelsPerUnit;

        warnRenderer.enabled = true;
        warnRenderer.transform.localPosition =
            new Vector3(dir.x * distance * 0.5f, 0.35f * BodyScale + dir.y * distance * 0.5f, 0f);
        warnRenderer.transform.localRotation =
            Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        warnRenderer.transform.localScale = new Vector3(distance / Mathf.Max(0.01f, spriteWidth), 1f, 1f);

        float blink = 0.55f + 0.25f * Mathf.Sin(Time.time * (8f + progress * 16f));
        warnRenderer.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.8f, progress) * blink);
    }

    private void HideWarning()
    {
        if (warnRenderer != null) warnRenderer.enabled = false;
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

        if (state == State.Charge)
        {
            // Saat menyeruduk: badan condong ke depan, siap menghantam.
            bodyRenderer.sprite = LemgoArt.Attack;
            bodyRenderer.color = new Color(1.15f, 0.8f, 0.75f, 1f);
            bodyVisual.localScale = Vector3.one * BodyScale;

            float lean = chargeDirection.x < 0f ? -0.22f : 0.22f;
            bodyVisual.localPosition = new Vector3(lean * BodyScale, BodyLocalY * BodyScale, 0f);
            return;
        }

        if (state == State.Slam)
        {
            // Denyut merah singkat sebagai tanda hentak bumi sedang keluar.
            bodyRenderer.sprite = LemgoArt.Attack;
            bodyRenderer.color = new Color(1.3f, 0.6f, 0.55f, 1f);
            bodyVisual.localScale = Vector3.one * (BodyScale * 1.08f);
            bodyVisual.localPosition = new Vector3(0f, BodyLocalY * BodyScale, 0f);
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
        slamRenderer.flipX = chargeDirection.x < 0f;
        slamRenderer.transform.localPosition = new Vector3(chargeDirection.x < 0f ? -1.5f : 1.5f, 0.45f, 0f);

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

        GameAudio.Play("enemy_die_heavy", 0.85f);

        if (bodyCollider != null) bodyCollider.enabled = false;
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
        }
        if (slamRenderer != null) slamRenderer.enabled = false;
        if (warnRenderer != null) warnRenderer.enabled = false;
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
