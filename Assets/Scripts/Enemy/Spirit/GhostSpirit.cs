using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arwah hantu dari skill karakter Valentine. Muncul di posisi musuh yang mati
/// oleh player, melayang mengejar musuh terdekat, lalu memberi damage 2 saat
/// menyentuhnya dan menghilang. Boss/mini boss kebal (lihat <see cref="IGhostTarget"/>).
/// Musuh yang dibunuh arwah tidak memunculkan arwah baru (tidak merantai).
/// </summary>
public class GhostSpirit : MonoBehaviour
{
    private static readonly List<IGhostTarget> Targets = new List<IGhostTarget>();
    private static int aliveCount;

    /// <summary>Jumlah arwah yang sedang hidup (dipakai batas maksimum skill).</summary>
    public static int AliveCount => aliveCount;

    private static readonly string[] BodyMask =
    {
        "....####....",
        "..########..",
        ".##########.",
        "############",
        "############",
        "##44####44##",
        "##44####44##",
        "############",
        "############",
        "############",
        "############",
        "############",
        "#.##.##.##.#",
        "..#..#..#..."
    };

    private static readonly Color32 BodyColor = new Color32(226, 246, 255, 225);
    private static readonly Color32 EyeColor = new Color32(38, 34, 52, 255);

    [SerializeField, Min(1)] private int ghostDamage = 2;
    [SerializeField, Min(0.5f)] private float moveSpeed = 7f;
    [SerializeField, Min(0.2f)] private float lifetime = 5f;
    [SerializeField, Min(0.1f)] private float touchDistance = 0.45f;
    [SerializeField, Min(1f)] private float searchRadius = 14f;
    [SerializeField] private int sortingOrder = 6;

    private static Sprite cachedSprite;

    private IGhostTarget target;
    private SpriteRenderer renderer;
    private Transform visual;
    private float age;
    private Vector2 drift;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Domain reload bisa dimatikan, jadi daftar target harus dibersihkan
        // setiap sesi Play baru.
        Targets.Clear();
        aliveCount = 0;
        cachedSprite = null;
    }

    public static void Register(IGhostTarget target)
    {
        if (target == null || Targets.Contains(target)) return;
        Targets.Add(target);
    }

    public static void Unregister(IGhostTarget target)
    {
        if (target == null) return;
        Targets.Remove(target);
    }

    /// <summary>Buat satu arwah di posisi tertentu (dipanggil skill Valentine).</summary>
    public static void Spawn(Vector3 position)
    {
        var go = new GameObject("GhostSpirit");
        go.transform.position = position;
        go.AddComponent<GhostSpirit>();
    }

    private void Awake()
    {
        aliveCount++;

        var visualGo = new GameObject("Visual");
        visualGo.transform.SetParent(transform, false);
        visual = visualGo.transform;

        renderer = visualGo.AddComponent<SpriteRenderer>();
        renderer.sprite = GhostSprite;
        renderer.sortingOrder = sortingOrder;

        drift = Random.insideUnitCircle.normalized * Random.Range(0.2f, 0.6f);
    }

    private void OnDestroy()
    {
        aliveCount = Mathf.Max(0, aliveCount - 1);
    }

    private void Update()
    {
        // Time.deltaTime otomatis 0 saat jeda, jadi arwah ikut berhenti.
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        float fade = Mathf.Clamp01((lifetime - age) / 0.7f);
        float pulse = 0.72f + 0.28f * Mathf.Sin(age * 9f);
        renderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fade * pulse + 0.15f));

        visual.localPosition = new Vector3(0f, Mathf.Sin(age * 7f) * 0.05f, 0f);

        if (target == null || !IsValid(target)) target = FindNearestTarget();

        if (target == null)
        {
            // Tidak ada musuh: melayang pelan ke atas sambil menunggu.
            transform.position += new Vector3(drift.x * 0.35f, 0.75f, 0f) * Time.deltaTime;
            return;
        }

        Vector2 position = transform.position;
        Vector2 toTarget = target.GhostPosition - position;
        float distance = toTarget.magnitude;

        if (distance <= touchDistance)
        {
            target.TakeGhostHit(ghostDamage);
            Destroy(gameObject);
            return;
        }

        Vector2 direction = toTarget / Mathf.Max(0.0001f, distance);
        transform.position = position + direction * (moveSpeed * Time.deltaTime);

        if (Mathf.Abs(direction.x) > 0.05f) renderer.flipX = direction.x < 0f;
    }

    private static bool IsValid(IGhostTarget candidate)
    {
        if (candidate == null) return false;
        if (!candidate.IsAlive) return false;
        return !candidate.GhostImmune;
    }

    private IGhostTarget FindNearestTarget()
    {
        IGhostTarget best = null;
        float bestDistance = searchRadius * searchRadius;
        Vector2 position = transform.position;

        for (int i = 0; i < Targets.Count; i++)
        {
            IGhostTarget candidate = Targets[i];
            if (!IsValid(candidate)) continue;

            float sqrDistance = (candidate.GhostPosition - position).sqrMagnitude;
            if (sqrDistance >= bestDistance) continue;

            bestDistance = sqrDistance;
            best = candidate;
        }

        return best;
    }

    /// <summary>Sprite arwah kecil yang digambar procedural sekali saja.</summary>
    private static Sprite GhostSprite
    {
        get
        {
            if (cachedSprite != null) return cachedSprite;

            int width = BodyMask[0].Length;
            int height = BodyMask.Length;
            var surface = new PixelSurface(width, height);

            for (int row = 0; row < height; row++)
            {
                string mask = BodyMask[row];
                int y = height - 1 - row;

                for (int x = 0; x < width; x++)
                {
                    char cell = mask[x];
                    if (cell == '#') surface.Px(x, y, BodyColor);
                    else if (cell == '4') surface.Px(x, y, EyeColor);
                }
            }

            cachedSprite = surface.ToSprite(20f, "GhostSpiritSprite");
            return cachedSprite;
        }
    }
}
