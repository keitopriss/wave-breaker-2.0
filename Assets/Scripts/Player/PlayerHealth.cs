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

    [Header("Debug")]
    [SerializeField] private bool enableDebugDamage = true;
    [SerializeField, Min(0f)] private float debugDamage = 10f;

    private float currentHealth;
    private bool isDead;
    private PlayerMovement movement;
    private WeaponController weapon;
    private Animator animator;
    private Rigidbody2D body;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDead => isDead;

    public float Normalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;

    private void Awake()
    {
        Instance = this;

        movement = GetComponent<PlayerMovement>();
        weapon = GetComponentInChildren<WeaponController>(true);
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();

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
    }
}
