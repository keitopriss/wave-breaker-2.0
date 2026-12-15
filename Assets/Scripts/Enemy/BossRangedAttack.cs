using UnityEngine;

/// <summary>
/// Serangan jarak jauh boss. Menembakkan proyektil ke arah player secara
/// berkala. Aktif hanya selama boss hidup dan player masih hidup.
/// </summary>
public class BossRangedAttack : MonoBehaviour
{
    private GraveCrawler boss;
    private PlayerHealth player;

    private float fireInterval = 2.4f;
    private float projectileSpeed = 5f;
    private int projectileDamage = 8;
    private float minDistance = 2.2f;
    private float maxDistance = 13f;
    private float timer;

    private bool configured;

    public void Configure(GraveCrawler owner, bool mini)
    {
        boss = owner;
        fireInterval = mini ? 2.6f : 2.1f;
        projectileSpeed = mini ? 5.2f : 5.2f;
        projectileDamage = mini ? 10 : 12;
        timer = mini ? 1.6f : 1.2f;
        configured = true;
    }

    private void Update()
    {
        if (!configured || boss == null || boss.IsDead) return;

        if (player == null) player = PlayerHealth.Instance;
        if (player == null || player.IsDead) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        Vector2 origin = (Vector2)transform.position + new Vector2(0f, boss.IsMiniBoss ? 0.95f : 1.1f);

        var playerCollider = player.GetComponent<Collider2D>();
        Vector2 aimPoint = playerCollider != null
            ? (Vector2)playerCollider.bounds.center
            : (Vector2)player.transform.position + new Vector2(0f, 0.6f);

        Vector2 toPlayer = aimPoint - origin;
        float distance = toPlayer.magnitude;

        if (distance < minDistance || distance > maxDistance)
        {
            timer = 0.4f;
            return;
        }

        // Rage mini boss: tembakan lebih cepat dan menyebar 5 arah.
        bool enraged = boss.IsEnraged;
        timer = fireInterval * (enraged ? 0.7f : 1f);

        if (!enraged)
        {
            EnemyProjectile.Spawn(origin, toPlayer, projectileSpeed, projectileDamage);
            return;
        }

        const int count = 5;
        const float spread = 24f; // derajat total

        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float angle = Mathf.Lerp(-spread * 0.5f, spread * 0.5f, t);
            Vector2 direction = Rotate(toPlayer, angle);
            EnemyProjectile.Spawn(origin, direction, projectileSpeed, projectileDamage);
        }
    }

    private static Vector2 Rotate(Vector2 vector, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
    }
}
