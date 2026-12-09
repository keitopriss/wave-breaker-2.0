using UnityEngine;

/// <summary>
/// Progres level gaya 20 Minutes Till Dawn:
/// kumpulkan XP, isi bar, lalu pause dan pilih 1 dari 3 kartu upgrade.
/// </summary>
public class PlayerLevel : MonoBehaviour
{
    public static PlayerLevel Instance { get; private set; }

    [Header("Level")]
    [SerializeField] private int level = 1;
    [SerializeField, Min(1)] private int xpToNext = 5;
    [SerializeField, Min(0)] private int xp;

    [Header("Orb XP")]
    [SerializeField, Min(0.5f)] private float pickupRadius = 2.2f;

    [Header("Kurva")]
    [SerializeField, Min(0)] private int xpGrowthPerLevel = 3;

    private int pendingLevelUps;
    private bool levelUpOpen;

    public int Level => level;
    public int Xp => xp;
    public int XpToNext => xpToNext;
    public float XpNormalized => xpToNext > 0 ? Mathf.Clamp01((float)xp / xpToNext) : 0f;
    public float PickupRadius => pickupRadius;
    public int PendingLevelUps => pendingLevelUps;

    public PlayerHealth Health { get; private set; }
    public PlayerMovement Movement { get; private set; }
    public WeaponController Weapon { get; private set; }

    private void Awake()
    {
        Instance = this;

        Health = GetComponent<PlayerHealth>();
        Movement = GetComponent<PlayerMovement>();
        Weapon = GetComponentInChildren<WeaponController>(true);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AddXp(int amount)
    {
        if (amount <= 0) return;

        xp += amount;

        while (xp >= xpToNext)
        {
            xp -= xpToNext;
            level++;
            xpToNext += xpGrowthPerLevel;
            pendingLevelUps++;
        }

        if (pendingLevelUps > 0) TryOpenLevelUp();
    }

    public void MultiplyPickupRadius(float factor)
    {
        pickupRadius = Mathf.Max(0.5f, pickupRadius * Mathf.Max(0.01f, factor));
    }

    private void TryOpenLevelUp()
    {
        if (levelUpOpen || pendingLevelUps <= 0) return;

        var ui = LevelUpUI.Instance;
        if (ui == null)
        {
            // Fallback kalau UI belum ada: pilih otomatis supaya progres tidak macet.
            while (pendingLevelUps > 0)
            {
                pendingLevelUps--;
                UpgradeLibrary.Apply(UpgradeLibrary.RollThree()[0], this);
            }
            return;
        }

        levelUpOpen = true;
        ui.Show(UpgradeLibrary.RollThree(), OnUpgradeChosen);
    }

    private void OnUpgradeChosen(UpgradeOption option)
    {
        UpgradeLibrary.Apply(option, this);
        pendingLevelUps = Mathf.Max(0, pendingLevelUps - 1);

        if (pendingLevelUps > 0)
        {
            var ui = LevelUpUI.Instance;
            if (ui != null) ui.Show(UpgradeLibrary.RollThree(), OnUpgradeChosen);
            else levelUpOpen = false;
        }
        else
        {
            levelUpOpen = false;
        }
    }
}
