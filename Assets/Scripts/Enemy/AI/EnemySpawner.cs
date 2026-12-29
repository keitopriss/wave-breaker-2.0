using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawner Spider. Memakai titik spawn ArenaManager kalau ada,
/// lalu menambah jumlah musuh mengikuti fase run.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField, Min(0f)] private float startDelay = 0.8f;
    [SerializeField, Min(0)] private int initialBurst = 4;
    [SerializeField, Min(0.1f)] private float spawnInterval = 1.4f;
    [SerializeField, Min(0.1f)] private float minSpawnInterval = 0.6f;
    [SerializeField, Min(0f)] private float intervalStepPerPhase = 0.1f;
    [SerializeField, Min(0f)] private float minSpawnDistance = 7.5f;

    [Header("Batas Hidup & Jeda Respawn")]
    [SerializeField, Min(1)] private int targetAlivePhase1 = 5;
    [SerializeField, Min(1)] private int targetAlivePhase2 = 7;
    [SerializeField, Min(0)] private int targetIncreasePerPhase = 1;
    [SerializeField, Min(0f)] private float respawnDelay = 1.5f;

    [Header("Hex Caster")]
    [SerializeField, Min(1)] private int hexStartPhase = 2;
    [SerializeField, Range(0f, 1f)] private float hexChancePhase2 = 0.35f;
    [SerializeField, Range(0f, 1f)] private float hexChanceLate = 0.3f;
    [SerializeField, Min(1)] private int hexMaxAliveEarly = 1;
    [SerializeField, Min(1)] private int hexMaxAliveMid = 2;
    [SerializeField, Min(1)] private int hexMaxAliveLate = 3;

    [Header("Lemgo (Tank Fase 3)")]
    [SerializeField, Min(1)] private int lemgoStartPhase = 3;
    [SerializeField, Min(0f)] private float lemgoPhaseDelay = 2f;
    [SerializeField, Min(0.1f)] private float lemgoRespawnInterval = 27f;
    [SerializeField, Min(1)] private int lemgoMaxAliveEarly = 1;
    [SerializeField, Min(1)] private int lemgoMaxAliveLate = 2;

    [Header("Ghost (Penyergap Fase 4)")]
    [SerializeField, Min(1)] private int ghostStartPhase = 4;
    [SerializeField, Min(0f)] private float ghostPhaseDelay = 10f;
    [SerializeField, Min(0.1f)] private float ghostRespawnInterval = 18f;
    [SerializeField, Min(1)] private int ghostMaxAliveEarly = 1;
    [SerializeField, Min(1)] private int ghostMaxAliveLate = 2;

    private readonly List<Spider> alive = new List<Spider>();
    private readonly List<HexCaster> hexAlive = new List<HexCaster>();
    private readonly List<Lemgo> lemgoAlive = new List<Lemgo>();
    private readonly List<Ghost> ghostAlive = new List<Ghost>();

    private ArenaManager arena;
    private ArenaDefinition arenaDef;
    private PlayerHealth player;
    private RunProgress progress;
    private float nextSpawnTime;
    private int burstLeft;
    private bool forceHexNext;
    private bool wasAtTarget;
    private float respawnReadyTime;
    private float lemgoReadyTime;
    private float lemgoNextTime;
    private float ghostReadyTime;
    private float ghostNextTime;

    private int Phase
    {
        get { return RunProgress.Instance != null ? RunProgress.Instance.Phase : 1; }
    }

    private float SpawnIntervalScale => arenaDef != null
        ? Mathf.Max(0.1f, arenaDef.SpawnIntervalMultiplier)
        : 1f;

    private float LemgoScale => arenaDef != null
        ? Mathf.Max(0.1f, arenaDef.LemgoIntervalMultiplier)
        : 1f;

    private float GhostScale => arenaDef != null
        ? Mathf.Max(0.1f, arenaDef.GhostIntervalMultiplier)
        : 1f;

    private float LemgoInterval => lemgoRespawnInterval * LemgoScale;
    private float LemgoPhaseDelay => lemgoPhaseDelay * LemgoScale;
    private float GhostInterval => ghostRespawnInterval * GhostScale;
    private float GhostPhaseDelay => ghostPhaseDelay * GhostScale;

    /// <summary>Jarak antar spawn; makin cepat tiap fase, plus pengali arena.</summary>
    private float CurrentInterval
    {
        get
        {
            float baseInterval = Mathf.Max(
                minSpawnInterval,
                spawnInterval - Mathf.Max(0, Phase - 1) * intervalStepPerPhase);
            return Mathf.Max(minSpawnInterval * SpawnIntervalScale, baseInterval * SpawnIntervalScale);
        }
    }

    /// <summary>Jumlah musuh hidup yang ditargetkan pada fase sekarang.</summary>
    private int TargetAlive
    {
        get
        {
            int phase = Mathf.Max(1, Phase);
            int baseTarget = phase <= 1
                ? targetAlivePhase1
                : targetAlivePhase2 + (phase - 2) * Mathf.Max(0, targetIncreasePerPhase);
            int bonus = arenaDef != null ? Mathf.Max(0, arenaDef.EnemyAliveBonus) : 0;
            return Mathf.Max(1, baseTarget + bonus);
        }
    }

    private int AliveCount => alive.Count + hexAlive.Count + lemgoAlive.Count + ghostAlive.Count;

    private void Start()
    {
        arena = FindAnyObjectByType<ArenaManager>();
        arenaDef = ArenaCatalog.Active;
        player = PlayerHealth.Instance;
        int burstBonus = arenaDef != null ? Mathf.Max(0, arenaDef.InitialBurstBonus) : 0;
        burstLeft = Mathf.Max(0, initialBurst + burstBonus);
        nextSpawnTime = Time.time + Mathf.Max(0f, startDelay);
        respawnReadyTime = 0f;
        wasAtTarget = false;

        progress = RunProgress.Instance;
        if (progress != null) progress.PhaseChanged += OnPhaseChanged;
    }

    private void OnDestroy()
    {
        if (progress != null) progress.PhaseChanged -= OnPhaseChanged;
    }

    private void OnPhaseChanged(int phase)
    {
        // Reset irama fase: hitungan mulai lagi dengan interval fase baru.
        burstLeft = 0;
        nextSpawnTime = Time.time;
        wasAtTarget = false;
        respawnReadyTime = 0f;

        // Hex Caster dijamin muncul begitu fase 2 dimulai.
        if (phase == hexStartPhase) forceHexNext = true;

        // Lemgo (tank) selalu datang terlambat: delay awal dihitung ulang
        // setiap fase 3+ dimulai, jadi tidak pernah muncul di awal fase.
        if (phase >= lemgoStartPhase)
        {
            lemgoReadyTime = Time.time + Mathf.Max(0f, LemgoPhaseDelay);
            lemgoNextTime = lemgoReadyTime;
        }

        // Ghost juga datang terlambat di fase 4+, dengan delay sendiri.
        if (phase >= ghostStartPhase)
        {
            ghostReadyTime = Time.time + Mathf.Max(0f, GhostPhaseDelay);
            ghostNextTime = ghostReadyTime;
        }
    }

    private void Update()
    {
        if (player == null) player = PlayerHealth.Instance;
        if (player == null || player.IsDead) return;

        CleanupAlive();

        // Sudah mencapai target: berhenti spawn. Saat pertama kali turun dari
        // target (setelah ada kill), mulai jeda respawn sebelum lanjut lagi.
        if (AliveCount >= TargetAlive)
        {
            wasAtTarget = true;
            return;
        }

        if (wasAtTarget)
        {
            respawnReadyTime = Time.time + Mathf.Max(0f, respawnDelay);
            wasAtTarget = false;
        }

        if (Time.time < respawnReadyTime) return;
        if (Time.time < nextSpawnTime) return;

        int freeSlots = Mathf.Max(1, TargetAlive - AliveCount);

        // Burst awal/spawn per tick tetap dibatasi sisa slot target.
        int spawnCount = Mathf.Clamp(burstLeft > 0 ? burstLeft : 1, 1, freeSlots);
        for (int i = 0; i < spawnCount; i++)
            SpawnOne();

        burstLeft = Mathf.Max(0, burstLeft - spawnCount);
        nextSpawnTime = Time.time + CurrentInterval;
    }

    private void SpawnOne()
    {
        Vector2 position = PickSpawnPoint();

        if (ShouldSpawnLemgo())
        {
            lemgoAlive.Add(Lemgo.Spawn(position));
            lemgoNextTime = Time.time + Mathf.Max(0.1f, LemgoInterval);
            return;
        }

        if (ShouldSpawnGhost())
        {
            ghostAlive.Add(Ghost.Spawn(position));
            ghostNextTime = Time.time + Mathf.Max(0.1f, GhostInterval);
            return;
        }

        if (ShouldSpawnHex())
        {
            hexAlive.Add(HexCaster.Spawn(position));
            return;
        }

        alive.Add(Spider.Spawn(position));
    }

    /// <summary>Hex Caster mulai muncul di fase 2, dibatasi jumlahnya.</summary>
    private bool ShouldSpawnHex()
    {
        int phase = Phase;
        if (phase < hexStartPhase) return false;
        if (hexAlive.Count >= HexMaxAlive) return false;

        // Jaminan satu Hex Caster di awal fase 2.
        if (forceHexNext)
        {
            forceHexNext = false;
            return true;
        }

        float t = Mathf.Clamp01((phase - hexStartPhase) / 8f);
        float chance = Mathf.Lerp(hexChancePhase2, hexChanceLate, t);
        float chanceScale = arenaDef != null ? Mathf.Max(0f, arenaDef.HexChanceMultiplier) : 1f;
        return Random.value < Mathf.Clamp01(chance * chanceScale);
    }

    /// <summary>
    /// Lemgo mulai fase 3, tapi hanya setelah delay awal fase habis dan
    /// jeda antar kemunculan lewat. Dibatasi jumlah hidupnya.
    /// </summary>
    private bool ShouldSpawnLemgo()
    {
        int phase = Phase;
        if (phase < lemgoStartPhase) return false;
        if (Time.time < lemgoReadyTime || Time.time < lemgoNextTime) return false;
        if (lemgoAlive.Count >= LemgoMaxAlive) return false;
        return true;
    }

    /// <summary>Ghost mulai fase 4, setelah delay fase dan jeda antar kemunculan.</summary>
    private bool ShouldSpawnGhost()
    {
        int phase = Phase;
        if (phase < ghostStartPhase) return false;
        if (Time.time < ghostReadyTime || Time.time < ghostNextTime) return false;
        if (ghostAlive.Count >= GhostMaxAlive) return false;
        return true;
    }

    private int GhostMaxAlive
    {
        get
        {
            int phase = Phase;
            return phase < ghostStartPhase + 2 ? ghostMaxAliveEarly : ghostMaxAliveLate;
        }
    }

    private int LemgoMaxAlive
    {
        get
        {
            int phase = Phase;
            return phase < lemgoStartPhase + 2 ? lemgoMaxAliveEarly : lemgoMaxAliveLate;
        }
    }

    private int HexMaxAlive
    {
        get
        {
            int phase = Phase;
            int baseMax;
            if (phase < hexStartPhase + 1) baseMax = hexMaxAliveEarly;
            else if (phase < 6) baseMax = hexMaxAliveMid;
            else baseMax = hexMaxAliveLate;

            int bonus = arenaDef != null ? Mathf.Max(0, arenaDef.HexMaxAliveBonus) : 0;
            return Mathf.Max(1, baseMax + bonus);
        }
    }

    private void CleanupAlive()
    {
        for (int i = alive.Count - 1; i >= 0; i--)
        {
            if (alive[i] == null) alive.RemoveAt(i);
        }

        for (int i = hexAlive.Count - 1; i >= 0; i--)
        {
            if (hexAlive[i] == null) hexAlive.RemoveAt(i);
        }

        for (int i = lemgoAlive.Count - 1; i >= 0; i--)
        {
            if (lemgoAlive[i] == null) lemgoAlive.RemoveAt(i);
        }

        for (int i = ghostAlive.Count - 1; i >= 0; i--)
        {
            if (ghostAlive[i] == null) ghostAlive.RemoveAt(i);
        }
    }

    private Vector2 PickSpawnPoint()
    {
        Vector2 playerPosition = player.transform.position;
        Vector2 best = playerPosition + Vector2.up * Mathf.Max(4f, minSpawnDistance);
        float bestDistance = -1f;

        if (arena != null && arena.SpawnPoints != null && arena.SpawnPoints.Length > 0)
        {
            for (int i = 0; i < 24; i++)
            {
                Transform point = arena.SpawnPoints[Random.Range(0, arena.SpawnPoints.Length)];
                if (point == null) continue;

                Vector2 candidate = point.position;
                float distance = Vector2.Distance(candidate, playerPosition);

                if (distance >= minSpawnDistance && IsFree(candidate, 0.5f))
                {
                    Vector2 finalPoint = arena.Clamp(candidate + Random.insideUnitCircle * 0.35f);
                    if (IsFree(finalPoint, 0.45f)) return finalPoint;
                }

                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            // Titik terbaik bisa saja jatuh di dalam prop setelah di-clamp;
            // cari titik acak yang bebas di dalam arena sebelum menyerah.
            Vector2 clampedBest = arena.Clamp(best);
            if (IsFree(clampedBest, 0.5f)) return clampedBest;

            for (int i = 0; i < 32; i++)
            {
                Vector2 areaMin = arena.InnerMin + new Vector2(0.75f, 0.75f);
                Vector2 areaMax = arena.InnerMax - new Vector2(0.75f, 0.75f);
                if (areaMax.x <= areaMin.x || areaMax.y <= areaMin.y) break;

                Vector2 candidate = new Vector2(
                    Random.Range(areaMin.x, areaMax.x),
                    Random.Range(areaMin.y, areaMax.y));

                if (Vector2.Distance(candidate, playerPosition) >= minSpawnDistance * 0.6f &&
                    IsFree(candidate, 0.5f))
                    return arena.Clamp(candidate);
            }

            return clampedBest;
        }

        // Fallback kalau scene tidak punya ArenaManager: pilih tepi arena.
        Vector2 center = arena != null ? arena.Center : Vector2.zero;
        Vector2 half = ((arena != null ? arena.Size : new Vector2(50f, 28f)) * 0.5f) - Vector2.one;

        for (int i = 0; i < 24; i++)
        {
            float side = Random.value;
            Vector2 candidate;

            if (side < 0.25f) candidate = new Vector2(Random.Range(-half.x, half.x), center.y + half.y);
            else if (side < 0.5f) candidate = new Vector2(Random.Range(-half.x, half.x), center.y - half.y);
            else if (side < 0.75f) candidate = new Vector2(center.x - half.x, Random.Range(-half.y, half.y));
            else candidate = new Vector2(center.x + half.x, Random.Range(-half.y, half.y));

            if (Vector2.Distance(candidate, playerPosition) >= minSpawnDistance && IsFree(candidate, 0.5f))
                return candidate;

            if (Vector2.Distance(candidate, playerPosition) > bestDistance)
            {
                bestDistance = Vector2.Distance(candidate, playerPosition);
                best = candidate;
            }
        }

        return best;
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
