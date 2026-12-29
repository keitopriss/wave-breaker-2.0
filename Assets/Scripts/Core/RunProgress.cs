using System;
using UnityEngine;

/// <summary>
/// Progres run berbasis waktu. Setiap fase punya durasi sendiri; saat waktu
/// habis, fase naik dan HUD memberi flash. Kill hanya dicatat untuk statistik.
/// Timer bisa dijeda sementara (mis. saat boss muncul) lewat SetPhaseTimerPaused.
/// </summary>
public class RunProgress : MonoBehaviour
{
    public static RunProgress Instance { get; private set; }

    [Header("Durasi Fase (detik)")]
    [SerializeField]
    private float[] phaseDurations = { 90f, 100f, 110f, 120f, 130f, 140f, 150f, 160f, 170f, 170f };

    private int totalKills;
    private int phase = 1;
    private float remainingTime;
    private bool timerPaused;
    private bool completed;

    /// <summary>Jumlah kill sejak run dimulai (statistik saja).</summary>
    public int TotalKills => totalKills;

    /// <summary>Fase sekarang, mulai dari 1.</summary>
    public int Phase => phase;

    /// <summary>Jumlah fase (mengikuti panjang daftar durasi).</summary>
    public int MaxPhase => Mathf.Max(1, phaseDurations != null ? phaseDurations.Length : 1);

    /// <summary>Sisa waktu fase sekarang dalam detik.</summary>
    public float RemainingTime => remainingTime;

    /// <summary>Durasi total fase sekarang dalam detik.</summary>
    public float PhaseDuration => DurationFor(phase);

    /// <summary>True kalau timer fase sedang dijeda (mis. boss belum mati).</summary>
    public bool IsTimerPaused => timerPaused;

    /// <summary>True kalau sudah mencapai fase terakhir.</summary>
    public bool IsMaxPhase => phase >= MaxPhase;

    /// <summary>Dipanggil setiap kali fase naik, membawa nomor fase baru.</summary>
    public event Action<int> PhaseChanged;

    /// <summary>Dipanggil sekali saat waktu fase terakhir habis.</summary>
    public event Action RunCompleted;

    private void Awake()
    {
        Instance = this;
        phase = 1;

        // Nilai default kalau komponen dibuat saat runtime tanpa data serialized.
        // Harus sama dengan field di atas: naik +10 detik per fase, cap di fase 9-10.
        if (phaseDurations == null || phaseDurations.Length == 0)
            phaseDurations = new[] { 90f, 100f, 110f, 120f, 130f, 140f, 150f, 160f, 170f, 170f };

        remainingTime = PhaseDuration;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (timerPaused || completed) return;
        if (remainingTime <= 0f) return;

        remainingTime -= Time.deltaTime;
        if (remainingTime > 0f) return;

        remainingTime = 0f;
        AdvancePhase();
    }

    private void AdvancePhase()
    {
        if (phase >= MaxPhase)
        {
            if (completed) return;

            completed = true;
            RunCompleted?.Invoke();
            return;
        }

        phase++;
        remainingTime = DurationFor(phase);
        PhaseChanged?.Invoke(phase);

        GameAudio.Play("phase_advance");
    }

    /// <summary>Hentikan/lanjutkan hitungan waktu fase (dipakai saat boss hidup).</summary>
    public void SetPhaseTimerPaused(bool paused)
    {
        timerPaused = paused;
    }

    private float DurationFor(int targetPhase)
    {
        if (phaseDurations == null || phaseDurations.Length == 0) return 120f;

        int index = Mathf.Clamp(targetPhase - 1, 0, phaseDurations.Length - 1);
        return Mathf.Max(1f, phaseDurations[index]);
    }

    /// <summary>Catat satu kill. Aman dipanggil walau belum ada RunProgress.</summary>
    public static void NotifyKill()
    {
        NotifyKill(Vector3.zero, false, false);
    }

    /// <summary>
    /// Catat kill beserta konteksnya: skill Valentine memakai posisi dan asal
    /// kill untuk memunculkan arwah (kecuali kalau yang mati adalah boss).
    /// </summary>
    public static void NotifyKill(Vector3 position, bool killedByGhost, bool isBoss)
    {
        if (Instance != null) Instance.RegisterKill();
        ValentineGhostSkill.NotifyKill(position, killedByGhost, isBoss);
    }

    public void RegisterKill()
    {
        totalKills++;
    }
}
