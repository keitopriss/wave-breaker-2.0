using UnityEngine;

/// <summary>
/// Serangan jarak jauh boss. Menembakkan proyektil ke arah player secara
/// berkala. Aktif hanya selama boss hidup dan player masih hidup.
/// </summary>
public class BossRangedAttack : MonoBehaviour
{
    private Spider boss;
    private PlayerHealth player;

    private float fireInterval = 2.4f;
    private float projectileSpeed = 5f;
    private int projectileDamage = 8;
    private float minDistance = 2.2f;
    private float maxDistance = 13f;
    private float timer;

    private bool configured;
    private bool miniBurstAlt;

    public void Configure(Spider owner, bool mini)
    {
        boss = owner;
        fireInterval = mini ? 2.2f : 2.1f;
        projectileSpeed = 5.2f;
        projectileDamage = mini ? 10 : 12;
        timer = mini ? 1.2f : 1.2f;
        miniBurstAlt = false;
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
        if (boss.IsEnraged)
        {
            timer = fireInterval * 0.8f;
            FireSpread(origin, toPlayer, 5, 24f);
            return;
        }

        // Mini boss sebelum rage: bergantian 1 proyektil dan 3 proyektil menyebar.
        if (boss.IsMiniBoss)
        {
            miniBurstAlt = !miniBurstAlt;
            timer = fireInterval;
            if (miniBurstAlt)
            {
                FireSpread(origin, toPlayer, 3, 18f);
                return;
            }
        }
        else
        {
            timer = fireInterval;
        }

        EnemyProjectile.Spawn(origin, toPlayer, projectileSpeed, projectileDamage);
    }

    private void FireSpread(Vector2 origin, Vector2 baseDirection, int count, float spread)
    {
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float angle = Mathf.Lerp(-spread * 0.5f, spread * 0.5f, t);
            Vector2 direction = Rotate(baseDirection, angle);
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
