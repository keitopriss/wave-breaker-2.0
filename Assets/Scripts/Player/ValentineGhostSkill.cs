using UnityEngine;

/// <summary>
/// Skill karakter Valentine: setiap musuh yang mati oleh player berubah menjadi
/// arwah hantu yang mengejar dan membunuh musuh lain dengan satu sentuhan.
/// Komponen ini hanya dipasang ke player kalau Valentine dipilih di menu.
/// </summary>
public class ValentineGhostSkill : MonoBehaviour
{
    public static ValentineGhostSkill Instance { get; private set; }

    /// <summary>Batas arwah hidup supaya arena tidak dibanjiri.</summary>
    public const int MaxGhosts = 6;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Domain reload bisa dimatikan; jangan sampai instance sesi lama nyangkut.
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// Dipanggil dari RunProgress setiap ada musuh mati. Hanya musuh yang dibunuh
    /// peluru player (bukan arwah) dan bukan boss yang memunculkan arwah.
    /// </summary>
    public static void NotifyKill(Vector3 position, bool killedByGhost, bool isBoss)
    {
        if (Instance == null) return;
        if (killedByGhost || isBoss) return;
        if (GhostSpirit.AliveCount >= MaxGhosts) return;

        GhostSpirit.Spawn(position + new Vector3(0f, 0.35f, 0f));
    }
}
