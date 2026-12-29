using UnityEngine;

/// <summary>
/// Memunculkan mini boss saat masuk fase 5 dan boss saat masuk fase 10.
/// Selama boss hidup, timer fase dijeda. Boss fase 10 memicu layar MENANG.
/// </summary>
public class BossSpawner : MonoBehaviour
{
    public static BossSpawner Instance { get; private set; }

    /// <summary>Boss yang sedang hidup (null kalau tidak ada).</summary>
    public static Spider ActiveBoss => Instance != null ? Instance.active : null;

    /// <summary>Dipanggil sekali saat mini boss/boss berhasil muncul.</summary>
    public event System.Action<Spider> BossSpawned;

    [Header("Fase Boss")]
    [SerializeField, Min(1)] private int miniBossPhase = 5;
    [SerializeField, Min(1)] private int bossPhase = 10;

    [Header("Spawn")]
    [SerializeField, Min(4f)] private float spawnDistance = 9f;

    private Spider active;
    private bool finalBoss;
    private bool spawnedMini;
    private bool spawnedBoss;
    private RunProgress progress;
    private ArenaManager arena;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (progress != null) progress.PhaseChanged -= OnPhaseChanged;
    }

    private void Start()
    {
        arena = FindAnyObjectByType<ArenaManager>();
        progress = RunProgress.Instance;
        if (progress != null) progress.PhaseChanged += OnPhaseChanged;
    }

    private void OnPhaseChanged(int phase)
    {
        if (phase == miniBossPhase && !spawnedMini)
        {
            spawnedMini = true;
            Spawn(false);
        }
        else if (phase == bossPhase && !spawnedBoss)
        {
            spawnedBoss = true;
            Spawn(true);
        }
    }

    private void Spawn(bool mini)
    {
        if (active != null) return;

        finalBoss = mini;

        active = Spider.SpawnBoss(PickSpawnPoint(), mini);
        active.BossDied += OnBossDied;

        if (progress != null) progress.SetPhaseTimerPaused(true);

        BossSpawned?.Invoke(active);

        GameAudio.Play("boss_warning");
    }

    private void OnBossDied(Spider boss)
    {
        if (boss != active) return;

        active.BossDied -= OnBossDied;
        active = null;

        if (finalBoss)
        {
            if (GameOverUI.Instance != null) GameOverUI.Instance.ShowVictory();
        }
        else if (progress != null)
        {
            progress.SetPhaseTimerPaused(false);
        }

        finalBoss = false;
    }

    private Vector2 PickSpawnPoint()
    {
        Vector2 playerPosition = PlayerHealth.Instance != null
            ? (Vector2)PlayerHealth.Instance.transform.position
            : (arena != null ? arena.Center : Vector2.zero);

        for (int i = 0; i < 24; i++)
        {
            Vector2 direction = Random.insideUnitCircle;
            if (direction.sqrMagnitude < 0.01f) direction = Vector2.up;
            direction.Normalize();

            Vector2 candidate = playerPosition + direction * spawnDistance;
            if (arena != null) candidate = arena.Clamp(candidate);

            if (Vector2.Distance(candidate, playerPosition) < spawnDistance * 0.7f) continue;
            if (!IsFree(candidate, 0.7f)) continue;

            return candidate;
        }

        Vector2 fallback = playerPosition + Vector2.up * spawnDistance;
        if (arena != null) fallback = arena.Clamp(fallback);
        if (IsFree(fallback, 0.7f)) return fallback;

        // Fallback terakhir: cari titik bebas di dalam arena supaya boss
        // tidak muncul di dalam pilar/batu atau di luar dinding.
        if (arena != null)
        {
            Vector2 areaMin = arena.InnerMin + new Vector2(1.2f, 1.2f);
            Vector2 areaMax = arena.InnerMax - new Vector2(1.2f, 1.2f);
            if (areaMax.x > areaMin.x && areaMax.y > areaMin.y)
            {
                for (int i = 0; i < 48; i++)
                {
                    Vector2 candidate = new Vector2(
                        Random.Range(areaMin.x, areaMax.x),
                        Random.Range(areaMin.y, areaMax.y));

                    if (Vector2.Distance(candidate, playerPosition) < 4f) continue;
                    if (!IsFree(candidate, 0.8f)) continue;
                    return candidate;
                }
            }
        }

        return fallback;
    }

    /// <summary>Pastikan titik spawn tidak berada di dalam batu/pilar.</summary>
    private static bool IsFree(Vector2 point, float radius)
    {
        var hits = Physics2D.OverlapCircleAll(point, radius);
        foreach (var hit in hits)
        {
            if (hit == null || hit.isTrigger) continue;
            if (hit.GetComponentInParent<PlayerHealth>() != null) continue;
            return false;
        }

        return true;
    }
}
