using UnityEngine;

/// <summary>
/// Rekor permanen antar sesi Play, disimpan di PlayerPrefs (pola sama
/// seperti CoinWallet). Rekor utama adalah fase tertinggi yang dicapai;
/// kill, level, dan koin disimpan sebagai rekor terpisah.
/// </summary>
public static class RunRecord
{
    private const string BestPhaseKey = "wavebreaker.record.bestPhase";
    private const string BestKillsKey = "wavebreaker.record.bestKills";
    private const string BestLevelKey = "wavebreaker.record.bestLevel";
    private const string BestCoinsKey = "wavebreaker.record.bestCoins";
    private const string WinsKey = "wavebreaker.record.wins";

    /// <summary>Hasil penyerahan satu run: kategori mana saja yang rekor baru.</summary>
    public struct Result
    {
        public bool NewPhase;
        public bool NewKills;
        public bool NewLevel;
        public bool NewCoins;
        public bool NewWin;

        /// <summary>True kalau ada rekor baru apa pun (untuk badge REKOR BARU!).</summary>
        public bool AnyRecord => NewPhase || NewKills || NewLevel || NewCoins || NewWin;
    }

    /// <summary>Fase tertinggi yang pernah dicapai (0 = belum ada run).</summary>
    public static int BestPhase => Mathf.Max(0, PlayerPrefs.GetInt(BestPhaseKey, 0));

    /// <summary>Kill terbanyak dalam satu run.</summary>
    public static int BestKills => Mathf.Max(0, PlayerPrefs.GetInt(BestKillsKey, 0));

    /// <summary>Level tertinggi yang dicapai dalam satu run.</summary>
    public static int BestLevel => Mathf.Max(0, PlayerPrefs.GetInt(BestLevelKey, 0));

    /// <summary>Koin terbanyak didapat dalam satu run.</summary>
    public static int BestCoins => Mathf.Max(0, PlayerPrefs.GetInt(BestCoinsKey, 0));

    /// <summary>Berapa kali run selesai sampai menang.</summary>
    public static int Wins => Mathf.Max(0, PlayerPrefs.GetInt(WinsKey, 0));

    /// <summary>True kalau belum ada run yang tercatat sama sekali.</summary>
    public static bool IsEmpty => BestPhase <= 0 && Wins <= 0;

    /// <summary>
    /// Catat hasil satu run. Kategori yang melampaui rekor lama disimpan
    /// dan ditandai di hasil. Aman dipanggil sekali per run dari layar akhir.
    /// </summary>
    public static Result Submit(int phase, int kills, int level, int coinsEarned, bool victory)
    {
        var result = new Result();
        bool changed = false;

        phase = Mathf.Max(0, phase);
        kills = Mathf.Max(0, kills);
        level = Mathf.Max(0, level);
        coinsEarned = Mathf.Max(0, coinsEarned);

        if (phase > BestPhase)
        {
            PlayerPrefs.SetInt(BestPhaseKey, phase);
            result.NewPhase = true;
            changed = true;
        }

        if (kills > BestKills)
        {
            PlayerPrefs.SetInt(BestKillsKey, kills);
            result.NewKills = true;
            changed = true;
        }

        if (level > BestLevel)
        {
            PlayerPrefs.SetInt(BestLevelKey, level);
            result.NewLevel = true;
            changed = true;
        }

        if (coinsEarned > BestCoins)
        {
            PlayerPrefs.SetInt(BestCoinsKey, coinsEarned);
            result.NewCoins = true;
            changed = true;
        }

        if (victory)
        {
            PlayerPrefs.SetInt(WinsKey, Wins + 1);
            result.NewWin = true;
            changed = true;
        }

        if (changed) PlayerPrefs.Save();

        return result;
    }

    /// <summary>Hapus semua rekor (dipakai tool editor Toko).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(BestPhaseKey);
        PlayerPrefs.DeleteKey(BestKillsKey);
        PlayerPrefs.DeleteKey(BestLevelKey);
        PlayerPrefs.DeleteKey(BestCoinsKey);
        PlayerPrefs.DeleteKey(WinsKey);
        PlayerPrefs.Save();
    }
}
