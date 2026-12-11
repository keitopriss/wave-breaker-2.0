using UnityEngine;

/// <summary>
/// Dompet koin permanen untuk belanja karakter dan senjata.
/// Total koin disimpan di PlayerPrefs supaya tetap ada antar sesi Play.
/// </summary>
public class CoinWallet : MonoBehaviour
{
    public static CoinWallet Instance { get; private set; }

    private const string PrefsKey = "wavebreaker.coins";

    [SerializeField, Min(0)] private int coins;

    private int earnedThisRun;

    public int Coins => coins;

    /// <summary>Koin yang didapat sejak run ini dimulai (reset saat scene diulang).</summary>
    public int EarnedThisRun => earnedThisRun;

    /// <summary>
    /// Baca total koin tersimpan tanpa perlu instance CoinWallet.
    /// Dipakai title screen / selection screen di scene menu.
    /// </summary>
    public static int ReadSavedCoins()
    {
        return Mathf.Max(0, PlayerPrefs.GetInt(PrefsKey, 0));
    }

    /// <summary>
    /// Potong saldo koin tersimpan (dipakai menu untuk beli karakter/senjata).
    /// Mengembalikan false kalau saldo tidak cukup.
    /// </summary>
    public static bool TrySpendSavedCoins(int amount)
    {
        if (amount <= 0) return true;

        int saved = Mathf.Max(0, PlayerPrefs.GetInt(PrefsKey, 0));
        if (saved < amount) return false;

        saved -= amount;
        PlayerPrefs.SetInt(PrefsKey, saved);
        PlayerPrefs.Save();

        if (Instance != null)
        {
            Instance.coins = saved;
            Instance.Changed?.Invoke(saved);
        }

        return true;
    }

    /// <summary>Dipanggil setiap total koin berubah (dipakai HUD).</summary>
    public event System.Action<int> Changed;

    private void Awake()
    {
        Instance = this;
        coins = Mathf.Max(0, PlayerPrefs.GetInt(PrefsKey, coins));
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Add(int amount)
    {
        if (amount == 0) return;

        coins = Mathf.Max(0, coins + amount);
        if (amount > 0) earnedThisRun += amount;

        PlayerPrefs.SetInt(PrefsKey, coins);
        Changed?.Invoke(coins);
    }

    [ContextMenu("Reset Koin (Debug)")]
    public void ResetCoins()
    {
        coins = 0;
        PlayerPrefs.SetInt(PrefsKey, 0);
        PlayerPrefs.Save();
        Changed?.Invoke(coins);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) Save();
    }

    private void OnApplicationQuit()
    {
        Save();
    }

    private void Save()
    {
        PlayerPrefs.SetInt(PrefsKey, coins);
        PlayerPrefs.Save();
    }
}
