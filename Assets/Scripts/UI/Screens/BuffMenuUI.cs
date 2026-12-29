using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Menu daftar buff yang sudah didapat. Tekan Tab untuk membuka/menutup.
/// Game pause selama menu terbuka, dan menu otomatis tertutup saat level up.
/// Semua digambar procedural dengan gaya pixel yang sama seperti HUD lain.
/// </summary>
public class BuffMenuUI : MonoBehaviour
{
    public static BuffMenuUI Instance { get; private set; }

    /// <summary>True saat menu sedang terbuka.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>Waktu unscaled saat menu terakhir ditutup (cegah tembakan tak sengaja).</summary>
    public static float LastClosedUnscaledTime { get; private set; }

    /// <summary>
    /// Reset state statis tiap masuk Play. Domain Reload bisa dimatikan
    /// (Enter Play Mode Options), jadi menu bisa "tertinggal terbuka"
    /// dari sesi sebelumnya dan memblokir tembakan.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        IsOpen = false;
        LastClosedUnscaledTime = float.NegativeInfinity;
    }

    [Header("Tombol")]
    [SerializeField] private Key toggleKey = Key.Tab;

    [Header("Tata Letak")]
    [SerializeField, Min(1f)] private float pixelsPerUnit = 26f;
    [SerializeField] private int sortingOrder = 150;

    private const int PanelWidth = 260;
    private const int PanelHeight = 244;
    private const int TitleY = 223;
    private const int InfoY = 208;
    private const int InfoDividerY = 203;
    private const int RowTop = 197;
    private const int RowPitch = 17;
    private const int RowTextScale = 2;
    private const int MaxRows = 8;
    private const int StatsDividerY = 60;
    private const int StatY1 = 46;
    private const int StatY2 = 30;
    private const int StatY3 = 14;
    private const int HintY = 4;

    private static readonly Color32 DividerColor = new Color32(90, 72, 50, 190);
    private static readonly Color32 InnerFrameColor = new Color32(70, 56, 40, 130);
    private static readonly Color32 DimText = new Color32(190, 176, 152, 255);
    private static readonly Color32 CountColor = new Color32(246, 196, 78, 255);

    private static Sprite whiteSprite;

    private Camera cam;
    private GameObject content;
    private SpriteRenderer overlay;
    private SpriteRenderer panelRenderer;
    private Texture2D panelTexture;
    private Sprite panelSprite;

    private void Awake()
    {
        Instance = this;
        IsOpen = false;

        cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        BuildContent();
        if (content != null) content.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (IsOpen)
        {
            IsOpen = false;
            if (Time.timeScale == 0f) Time.timeScale = 1f;
        }

        if (panelSprite != null) Destroy(panelSprite);
        if (panelTexture != null) Destroy(panelTexture);
    }

    private void BuildContent()
    {
        content = new GameObject("Content");
        content.transform.SetParent(transform, false);

        overlay = CreateRenderer("Overlay", sortingOrder - 10, content.transform);
        overlay.sprite = GetWhiteSprite();
        overlay.color = new Color(0f, 0f, 0f, 0.62f);

        panelRenderer = CreateRenderer("Panel", sortingOrder, content.transform);

        // Harus di depan near clip plane kamera (sama seperti kartu level up).
        panelRenderer.transform.localPosition = new Vector3(0f, 0f, 1.2f);
    }

    private SpriteRenderer CreateRenderer(string name, int order, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = order;
        return renderer;
    }

    private void Update()
    {
        // Layar level up selalu menang; jangan biarkan dua menu terbuka.
        if (LevelUpUI.Instance != null && LevelUpUI.Instance.IsOpen)
        {
            if (IsOpen) ForceClose();
            return;
        }

        // Menu jeda tidak boleh ditembus Tab.
        if (PauseMenuUI.IsOpen) return;

        // Player mati / Game Over menutup menu buff.
        if (GameOverUI.IsOpen) return;
        if (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead) return;

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        var key = keyboard[toggleKey];
        if (key != null && key.wasPressedThisFrame) Toggle();
    }

    private void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (IsOpen) return;

        IsOpen = true;
        GameAudio.Play("ui_pause_open");
        Time.timeScale = 0f;

        Draw();
        if (content != null) content.SetActive(true);
        UpdateOverlaySize();
    }

    public void Close(bool restoreTimeScale = true)
    {
        if (!IsOpen) return;

        IsOpen = false;
        LastClosedUnscaledTime = Time.unscaledTime;

        if (content != null) content.SetActive(false);
        if (restoreTimeScale) Time.timeScale = 1f;
        if (restoreTimeScale) GameAudio.Play("ui_pause_close");
    }

    /// <summary>Tutup menu tanpa mengubah timeScale (dipakai saat level up muncul).</summary>
    public void ForceClose()
    {
        Close(false);
    }

    private void UpdateOverlaySize()
    {
        if (cam == null || overlay == null) return;

        float height = cam.orthographicSize * 2f;
        float width = height * cam.aspect;

        overlay.transform.localPosition = new Vector3(0f, 0f, 0.7f);
        overlay.transform.localScale = new Vector3(width, height, 1f);
    }

    private void Draw()
    {
        var surface = new PixelSurface(PanelWidth, PanelHeight);
        surface.Clear(PixelPalette.Clear);
        surface.Panel(PanelWidth, PanelHeight, PixelPalette.Panel, PixelPalette.Border);
        surface.Frame(3, 3, PanelWidth - 6, PanelHeight - 6, InnerFrameColor);

        var level = PlayerLevel.Instance;

        PixelFont.DrawCentered(surface, "BUFF", PanelWidth / 2, TitleY, PixelPalette.Gold, 3, true);

        if (level != null)
        {
            PixelFont.Draw(surface, "LV " + level.Level, 12, InfoY, PixelPalette.Text, 1);

            string total = "TOTAL " + level.TotalUpgrades;
            int totalWidth = PixelFont.Measure(total, 1);
            PixelFont.Draw(surface, total, PanelWidth - 12 - totalWidth, InfoY, PixelPalette.Text, 1);
        }

        surface.Fill(10, InfoDividerY, PanelWidth - 20, 1, DividerColor);

        int shown = DrawUpgradeRows(surface, level);
        if (shown == 0) DrawEmptyState(surface);

        surface.Fill(10, StatsDividerY, PanelWidth - 20, 1, DividerColor);

        DrawStats(surface, level);

        PixelFont.DrawCentered(surface, "TAB = TUTUP   X = JUMLAH", PanelWidth / 2, HintY, DimText, 1);

        ApplySurface(surface);
    }

    private int DrawUpgradeRows(PixelSurface surface, PlayerLevel level)
    {
        if (level == null) return 0;

        int shown = 0;
        var order = level.UpgradeOrder;

        for (int i = 0; i < order.Count && shown < MaxRows; i++)
        {
            var option = UpgradeLibrary.GetById(order[i]);
            if (option == null) continue;

            int count = level.UpgradeCounts.TryGetValue(option.Id, out int value) ? value : 1;
            int rowY = RowTop - 10 - shown * RowPitch;

            PixelIcons.Draw(surface, option.Icon, 22, rowY + 5, 1);
            PixelFont.Draw(surface, option.Name, 38, rowY, PixelPalette.Text, RowTextScale);
            PixelFont.Draw(surface, "X" + count, 150, rowY, CountColor, RowTextScale);
            PixelFont.Draw(surface, option.Effect, 205, rowY, PixelPalette.Cyan, RowTextScale);

            shown++;
        }

        return shown;
    }

    private static void DrawEmptyState(PixelSurface surface)
    {
        PixelFont.DrawCentered(surface, "BELUM ADA UPGRADE", PanelWidth / 2, 120, PixelPalette.Text, 2, true);
        PixelFont.DrawCentered(surface, "NAIKKAN LEVEL UNTUK MEMILIH", PanelWidth / 2, 104, DimText, 1);
    }

    private static void DrawStats(PixelSurface surface, PlayerLevel level)
    {
        if (level == null) return;

        var weapon = level.Weapon;
        var movement = level.Movement;
        var health = level.Health;

        int damage = weapon != null ? weapon.BulletDamage : 0;
        float rate = weapon != null ? 1f / Mathf.Max(0.01f, weapon.FireCooldown) : 0f;
        float reload = weapon != null ? weapon.ReloadTime : 0f;
        int magazine = weapon != null ? weapon.MagazineSize : 0;
        float moveSpeed = movement != null ? movement.MoveSpeed : 0f;
        int hp = health != null ? Mathf.CeilToInt(health.CurrentHealth) : 0;
        int maxHp = health != null ? Mathf.CeilToInt(health.MaxHealth) : 0;
        float pickup = level.PickupRadius;
        float bulletSpeed = weapon != null ? weapon.BulletSpeed : 0f;

        string line1 = "DMG " + damage + "  RATE " + F(rate) + "  RELOAD " + F(reload);
        string line2 = "MAG " + magazine + "  MOVE " + F(moveSpeed) + "  HP " + hp + "/" + maxHp;
        string line3 = "PICKUP " + F(pickup) + "  BULLET " + F(bulletSpeed);

        PixelFont.Draw(surface, line1, 12, StatY1, PixelPalette.Text, 2);
        PixelFont.Draw(surface, line2, 12, StatY2, PixelPalette.Text, 2);
        PixelFont.Draw(surface, line3, 12, StatY3, PixelPalette.Text, 2);
    }

    private static string F(float value)
    {
        return value.ToString("0.0", CultureInfo.InvariantCulture);
    }

    private void ApplySurface(PixelSurface surface)
    {
        if (panelRenderer == null) return;

        if (panelTexture == null)
        {
            panelTexture = surface.ToTexture("BuffMenuTexture");
            panelSprite = PixelSurface.ToSprite(panelTexture, pixelsPerUnit, "BuffMenuSprite");
            panelRenderer.sprite = panelSprite;
            return;
        }

        panelTexture.SetPixels32(surface.Pixels);
        panelTexture.Apply(false, false);
    }

    private static Sprite GetWhiteSprite()
    {
        if (whiteSprite != null) return whiteSprite;

        var surface = new PixelSurface(1, 1);
        surface.Clear(PixelPalette.White);
        whiteSprite = surface.ToSprite(1f, "WhitePixel");
        return whiteSprite;
    }
}
