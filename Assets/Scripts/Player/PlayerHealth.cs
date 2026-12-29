using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// HP player. Max 100 dan bisa ditingkatkan lewat kartu upgrade.
/// Tombol F2 (debug) memberi damage supaya bar HP bisa dites tanpa musuh.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance { get; private set; }

    [Header("HP")]
    [SerializeField, Min(1f)] private float maxHealth = 100f;

    [Header("Hurt")]
    [SerializeField, Min(0f)] private float invulnerabilityTime = 0.6f;
    [SerializeField, Min(0f)] private float hurtFlashTime = 0.08f;

    [Header("Debug")]
    [SerializeField] private bool enableDebugDamage = true;
    [SerializeField, Min(0f)] private float debugDamage = 10f;

    private float currentHealth;
    private bool isDead;
    private float invulnerableUntil;
    private PlayerMovement movement;
    private WeaponController weapon;
    private Animator animator;
    private Rigidbody2D body;
    private SpriteRenderer spriteRenderer;
    private Coroutine hurtFlashRoutine;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDead => isDead;

    /// <summary>True selama player masih kebal setelah baru saja kena pukulan.</summary>
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    /// <summary>Dipanggil sekali saat HP habis (dipakai layar Game Over).</summary>
    public event System.Action Died;

    public float Normalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;

    private void Awake()
    {
        Instance = this;

        movement = GetComponent<PlayerMovement>();
        weapon = GetComponentInChildren<WeaponController>(true);
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        currentHealth = maxHealth;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!enableDebugDamage || isDead) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f2Key.wasPressedThisFrame)
            TakeDamage(debugDamage);
    }

    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);

        if (currentHealth <= 0f) Die();
        else GameAudio.Play("player_hit");
    }

    /// <summary>
    /// Damage dari musuh. Punya jeda kebal singkat supaya beberapa spider
    /// tidak menguras HP dalam satu frame. Damage debug F2 tetap lewat TakeDamage.
    /// </summary>
    public bool TakeHit(float amount)
    {
        if (isDead || amount <= 0f) return false;
        if (IsInvulnerable) return false;

        invulnerableUntil = Time.time + Mathf.Max(0f, invulnerabilityTime);
        TakeDamage(amount);

        if (!isDead)
        {
            if (hurtFlashRoutine != null) StopCoroutine(hurtFlashRoutine);
            hurtFlashRoutine = StartCoroutine(HurtFlashRoutine());
        }

        return true;
    }

    private System.Collections.IEnumerator HurtFlashRoutine()
    {
        if (spriteRenderer == null) yield break;

        Color original = spriteRenderer.color;
        spriteRenderer.color = new Color(1f, 0.35f, 0.35f, original.a);

        yield return new WaitForSeconds(Mathf.Max(0f, hurtFlashTime));

        spriteRenderer.color = original;
        hurtFlashRoutine = null;
    }

    public void Heal(float amount)
    {
        if (isDead || amount <= 0f) return;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
    }

    public void AddMaxHealth(float amount, bool healSameAmount = true)
    {
        if (amount <= 0f) return;

        maxHealth += amount;
        if (healSameAmount) currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        else currentHealth = Mathf.Min(currentHealth, maxHealth);
    }

    private void Die()
    {
        isDead = true;
        currentHealth = 0f;

        if (movement != null) movement.enabled = false;
        if (weapon != null) weapon.enabled = false;

        if (body != null) body.linearVelocity = Vector2.zero;
        if (animator != null) animator.SetBool("Dead", true);

        Died?.Invoke();

        GameAudio.Play("player_die");
    }
}
