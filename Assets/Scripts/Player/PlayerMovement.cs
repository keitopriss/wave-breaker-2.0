using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gerak top-down 8 arah dengan 2 tampilan animasi (Down & Side).
/// Arah horizontal memakai tampilan samping + flipX, selain itu memakai tampilan depan.
/// Input memakai Project-wide Actions (Player/Move dan Player/Sprint untuk dash).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Kecepatan Gerak")]
    [SerializeField, Min(0f)] private float moveSpeed = 4f;
    [SerializeField, Min(0f)] private float acceleration = 45f;
    [SerializeField, Min(0f)] private float deceleration = 60f;

    [Header("Dash (tombol Sprint)")]
    [SerializeField, Min(0f)] private float dashSpeed = 12f;
    [SerializeField, Min(0f)] private float dashDuration = 0.33333334f;
    [SerializeField, Min(0f)] private float dashCooldown = 0.6f;

    [Header("Referensi")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    private Rigidbody2D rb;
    private InputAction moveAction;
    private InputAction dashAction;

    private Vector2 moveInput;
    private Vector2 facing = Vector2.down;
    private int lastHorizontal = 1;
    private bool sideFacing;
    private bool isDashing;
    private float dashTimeLeft;
    private float dashCooldownLeft;
    private float footstepDistanceAccumulator;

    // Terpental saat kena serangan musuh: input ditahan sebentar.
    private Vector2 knockbackVelocity;
    private float knockbackTimeLeft;
    private float knockbackDuration;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (animator == null) animator = GetComponent<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        var actions = InputSystem.actions;
        if (actions == null)
        {
            Debug.LogWarning("[PlayerMovement] Project-wide Input Actions belum di-assign.", this);
            return;
        }

        moveAction = actions.FindAction("Player/Move", false);
        dashAction = actions.FindAction("Player/Sprint", false);

        moveAction?.Enable();
        dashAction?.Enable();
    }

    private void OnDisable()
    {
        moveAction?.Disable();
        dashAction?.Disable();
    }

    private void Update()
    {
        moveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

        if (moveInput.sqrMagnitude > 0.01f)
        {
            facing = moveInput.normalized;

            if (Mathf.Abs(moveInput.x) > 0.01f)
                lastHorizontal = moveInput.x > 0f ? 1 : -1;
        }

        UpdateFacing();
        UpdateDash();
        UpdateAnimator();
        UpdateFootstep();
    }

    /// <summary>Pengali kecepatan gerak (dipakai kartu upgrade).</summary>
    public void MultiplyMoveSpeed(float factor)
    {
        moveSpeed = Mathf.Clamp(moveSpeed * Mathf.Clamp(factor, 0.2f, 2f), 1f, 15f);
    }

    /// <summary>
    /// Dorong player menjauh (mis. diseruduk Lemgo). Gerakan input ditahan
    /// sesaat, lalu kecepatan terpental memudar sampai kontrol kembali.
    /// </summary>
    public void ApplyKnockback(Vector2 direction, float force, float duration)
    {
        if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
        direction.Normalize();

        knockbackVelocity = direction * Mathf.Max(0f, force);
        knockbackDuration = Mathf.Max(0.05f, duration);
        knockbackTimeLeft = knockbackDuration;
        isDashing = false;
    }

    private void FixedUpdate()
    {
        if (knockbackTimeLeft > 0f)
        {
            knockbackTimeLeft = Mathf.Max(0f, knockbackTimeLeft - Time.fixedDeltaTime);

            // Kecepatan terpental memudar linear sampai habis.
            float t = knockbackDuration > 0f ? knockbackTimeLeft / knockbackDuration : 0f;
            rb.linearVelocity = knockbackVelocity * t;
            return;
        }

        if (isDashing)
        {
            rb.linearVelocity = facing * dashSpeed;
            return;
        }

        Vector2 targetVelocity = moveInput * moveSpeed;
        float rate = moveInput.sqrMagnitude > 0.0001f ? acceleration : deceleration;
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, targetVelocity, rate * Time.fixedDeltaTime);
    }

    private void UpdateFacing()
    {
        bool moving = moveInput.sqrMagnitude > 0.01f;

        // Sprite depan hanya untuk gerak ke bawah / diagonal bawah.
        bool downward = facing.y < -0.01f && Mathf.Abs(facing.y) >= Mathf.Abs(facing.x);
        bool wantSide = moving && !downward;

        if (wantSide != sideFacing)
        {
            sideFacing = wantSide;
            if (animator != null) animator.SetBool("Side", sideFacing);
        }

        if (spriteRenderer == null) return;

        if (!wantSide)
        {
            // Diam atau menghadap bawah: selalu tampilan depan.
            spriteRenderer.flipX = false;
            return;
        }

        // Gerak lurus ke atas memakai arah horizontal terakhir.
        bool faceLeft = Mathf.Abs(facing.x) > 0.01f ? facing.x < 0f : lastHorizontal < 0;
        spriteRenderer.flipX = faceLeft;
    }

    private void UpdateDash()
    {
        if (dashCooldownLeft > 0f) dashCooldownLeft -= Time.deltaTime;

        if (isDashing)
        {
            dashTimeLeft -= Time.deltaTime;
            if (dashTimeLeft <= 0f) isDashing = false;
            return;
        }

        if (dashAction == null || dashCooldownLeft > 0f) return;
        if (!dashAction.WasPressedThisFrame() || moveInput.sqrMagnitude < 0.01f) return;

        isDashing = true;
        dashTimeLeft = dashDuration;
        dashCooldownLeft = dashCooldown;
        facing = moveInput.normalized;

        if (animator != null) animator.SetTrigger("Dash");

        GameAudio.Play("dash");
    }

    /// <summary>Langkah kaki pelan berdasarkan jarak tempuh (bukan saat dash/terpental).</summary>
    private void UpdateFootstep()
    {
        if (isDashing || knockbackTimeLeft > 0f || rb == null ||
            moveInput.sqrMagnitude < 0.01f)
        {
            footstepDistanceAccumulator = 0f;
            return;
        }

        footstepDistanceAccumulator += rb.linearVelocity.magnitude * Time.deltaTime;
        if (footstepDistanceAccumulator < 1.4f) return;

        footstepDistanceAccumulator = 0f;
        GameAudio.Play("footstep");
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        float targetSpeed = Mathf.Clamp01(moveInput.magnitude);
        animator.SetFloat("Speed", targetSpeed, 0.08f, Time.deltaTime);
    }

    /// <summary>Arah hadap terakhir (8 arah) dalam koordinat dunia.</summary>
    public Vector2 Facing => facing;

    /// <summary>True jika sprite badan sedang memakai tampilan samping.</summary>
    public bool IsSideFacing => sideFacing;

    /// <summary>Kecepatan gerak saat ini (upgrade Move Speed mengubah ini).</summary>
    public float MoveSpeed => moveSpeed;
}
