using UnityEngine;

/// <summary>
/// Peluru pistol: melaju lurus sesuai arah tembak, hancur saat kena target atau setelah lifetime.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Bullet : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float lifetime = 2f;

    private Rigidbody2D body;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
    }

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }

    public void Initialize(Vector2 direction, float speed)
    {
        if (body == null) body = GetComponent<Rigidbody2D>();

        Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        body.linearVelocity = dir * speed;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null) return;

        var target = other.GetComponentInParent<TargetDummy>();
        if (target != null) target.Hit();

        Destroy(gameObject);
    }
}
