using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Peluru: melaju lurus sesuai arah tembak, hancur saat kena target atau
/// setelah lifetime. Mode pierce (sniper): peluru tidak hancur saat kena
/// musuh — ia menembus dan mengenai setiap musuh sekali — tetapi tetap
/// hancur saat menabrak permukaan solid.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Bullet : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float lifetime = 2f;
    [SerializeField, Min(1)] private int damage = 1;

    private Rigidbody2D body;
    private bool piercing;
    private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();

        // Peluru cepat (sniper 22 unit/dtk) wajib Continuous supaya tidak
        // melompati musuh di antara dua langkah fisika.
        if (body != null) body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
    }

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }

    public void Initialize(Vector2 direction, float speed)
    {
        Initialize(direction, speed, damage);
    }

    public void Initialize(Vector2 direction, float speed, int damageAmount)
    {
        Initialize(direction, speed, damageAmount, false);
    }

    public void Initialize(Vector2 direction, float speed, int damageAmount, bool pierce)
    {
        if (body == null) body = GetComponent<Rigidbody2D>();

        piercing = pierce;
        hitTargets.Clear();

        damage = Mathf.Max(1, damageAmount);

        Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        body.linearVelocity = dir * speed;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null) return;

        var target = other.GetComponentInParent<IDamageable>();
        if (target != null)
        {
            // Pierce: satu peluru hanya boleh mengenai musuh yang sama sekali.
            if (hitTargets.Contains(target)) return;
            hitTargets.Add(target);

            target.TakeHit(damage);
            if (!piercing) Destroy(gameObject);
            return;
        }

        // Abaikan trigger lain (orb XP, koin, proyektil musuh).
        if (other.isTrigger) return;

        Destroy(gameObject);
    }
}
