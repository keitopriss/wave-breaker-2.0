using UnityEngine;

/// <summary>
/// Menyimpan ukuran arena, titik spawn musuh, dan helper batas arena.
/// Dipakai oleh wave/enemy system pada tahap berikutnya.
/// </summary>
public class ArenaManager : MonoBehaviour
{
    [SerializeField] private Vector2 arenaSize = new Vector2(50f, 28f);
    [SerializeField] private Vector2 arenaCenter = Vector2.zero;
    [SerializeField] private Transform[] spawnPoints = new Transform[0];

    public Vector2 Size => arenaSize;
    public Vector2 Center => arenaCenter;
    public Transform[] SpawnPoints => spawnPoints;

    /// <summary>Atur ukuran, tengah, dan spawn point (dipakai ArenaFactory).</summary>
    public void Configure(Vector2 size, Vector2 center, Transform[] points)
    {
        arenaSize = size;
        arenaCenter = center;
        spawnPoints = points ?? new Transform[0];
    }

    public Vector2 InnerMin => arenaCenter - (arenaSize * 0.5f) + Vector2.one;
    public Vector2 InnerMax => arenaCenter + (arenaSize * 0.5f) - Vector2.one;

    public Vector2 Clamp(Vector2 position)
    {
        return new Vector2(
            Mathf.Clamp(position.x, InnerMin.x, InnerMax.x),
            Mathf.Clamp(position.y, InnerMin.y, InnerMax.y));
    }

    public bool Contains(Vector2 position, float margin = 0f)
    {
        return position.x >= InnerMin.x - margin && position.x <= InnerMax.x + margin
            && position.y >= InnerMin.y - margin && position.y <= InnerMax.y + margin;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 0.85f, 1f, 0.8f);
        Gizmos.DrawWireCube(arenaCenter, arenaSize);

        Gizmos.color = new Color(0.55f, 1f, 0.65f, 0.9f);
        foreach (var point in spawnPoints)
        {
            if (point == null) continue;
            Gizmos.DrawWireSphere(point.position, 0.35f);
        }
    }
}
