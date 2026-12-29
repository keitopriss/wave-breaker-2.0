using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Collider props arena (batu & pilar di bawah "Arena/Props").
/// Dipakai Ghost (arwah) supaya bisa menembus batu/pilar; musuh darat lain
/// tetap bertabrakan dan menghindarinya lewat probe avoidance masing-masing.
/// </summary>
public static class ArenaProps
{
    private static readonly List<Collider2D> cached = new List<Collider2D>();
    private static bool gathered;

    /// <summary>
    /// Domain reload bisa dimatikan (Enter Play Mode Options), jadi cache
    /// collider scene lama harus dibuang tiap masuk Play.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        cached.Clear();
        gathered = false;
    }

    /// <summary>
    /// Buang cache collider props. Dipanggil bootstrap setelah arena baru
    /// di-instansiasi supaya musuh memakai collider arena yang aktif.
    /// </summary>
    public static void Invalidate()
    {
        cached.Clear();
        gathered = false;
    }

    /// <summary>True kalau collider ini milik batu/pilar arena.</summary>
    public static bool IsProp(Collider2D collider)
    {
        if (collider == null) return false;

        EnsureGathered();

        for (int i = 0; i < cached.Count; i++)
        {
            if (cached[i] == collider) return true;
        }

        // Cadangan: kenali dari nama objeknya (mis. prop yang dibuat
        // setelah cache terisi).
        string name = collider.gameObject.name;
        return name.StartsWith("Rock_") || name.StartsWith("Pillar_");
    }

    /// <summary>
    /// Buat collider musuh mengabaikan semua props arena, jadi musuh bisa
    /// melewati batu/pilar tanpa tertahan atau tersangkut di sudutnya.
    /// </summary>
    public static void IgnoreCollisions(Collider2D enemyCollider)
    {
        if (enemyCollider == null) return;

        EnsureGathered();

        for (int i = 0; i < cached.Count; i++)
        {
            var prop = cached[i];
            if (prop != null && prop != enemyCollider)
                Physics2D.IgnoreCollision(enemyCollider, prop, true);
        }
    }

    private static void EnsureGathered()
    {
        if (gathered) return;

        var propsRoot = GameObject.Find("Props");
        if (propsRoot != null)
        {
            var found = propsRoot.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null && !cached.Contains(found[i]))
                    cached.Add(found[i]);
            }
        }

        // Cadangan: ambil juga prop berdasarkan pola nama Rock_n/Pillar_n,
        // supaya tetap jalan kalau hierarki scene berubah.
        var all = Object.FindObjectsByType<BoxCollider2D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            string name = all[i].gameObject.name;
            if ((name.StartsWith("Rock_") || name.StartsWith("Pillar_")) && !cached.Contains(all[i]))
                cached.Add(all[i]);
        }

        // Baru kunci cache kalau benar-benar menemukan prop; kalau scene
        // belum siap, coba lagi di panggilan berikutnya.
        gathered = cached.Count > 0;
    }
}
