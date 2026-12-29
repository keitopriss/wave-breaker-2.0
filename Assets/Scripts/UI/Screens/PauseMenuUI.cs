using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu jeda. Tekan Esc untuk membuka/menutup. Game berhenti selama menu
/// terbuka, dan menu berisi Lanjutkan / Ulangi Run / Menu Utama.
/// Digambar procedural dengan gaya pixel yang sama seperti Buff Menu.
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    public static PauseMenuUI Instance { get; private set; }

    /// <summary>True saat menu sedang terbuka.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>Waktu unscaled saat menu terakhir ditutup (cegah tembakan tak sengaja).</summary>
    public static float LastClosedUnscaledTime { get; private set; }

    /// <summary>
    /// Reset state statis tiap masuk Play. Domain Reload bisa dimatikan
    /// (Enter Play Mode Options), jadi timestamp sesi lama harus dibuang.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        IsOpen = false;
        LastClosedUnscaledTime = float.NegativeInfinity;
    }

    [Header("Tombol")]
    [SerializeField] private Key toggleKey = Key.Escape;

    [Header("Tata Letak")]
    [SerializeField, Min(1f)] private float pixelsPerUnit = 26f;
    [SerializeField] private int sortingOrder = 190;

    private const int PanelWidth = 232;
    private const int PanelHeight = 186;

    private const int TitleY = 160;
    private const int StatsDividerY = 146;
    private const int StatY1 = 130;
    private const int StatY2 = 114;
    private const int ButtonsDividerY = 108;
    private const int ButtonTopY = 86;
    private const int ButtonPitch = 22;
    private const int HintDividerY = 30;
    private const int HintY = 12;

    private const int RowLeft = 10;
    private const int RowRightMargin = 10;
    private const int RowHeight = 22;
    private const int RowTextX = 30;
    private const int RowTextScale = 2;
    private const int ChevronX = 17;

    // Ikon keycap Esc di baris LANJUTKAN (tombol untuk menutup pause).
    private const int EscKeyWidth = 34;
    private const int EscKeyHeight = 16;

    private static readonly string[] Labels = { "LANJUTKAN", "ULANGI RUN", "MENU UTAMA" };

    private static readonly Color32 DividerColor = new Color32(90, 72, 50, 190);
    private static readonly Color32 InnerFrameColor = new Color32(70, 56, 40, 130);
    private static readonly Color32 DimText = new Color32(190, 176, 152, 255);

    private static Sprite whiteSprite;

    private Camera cam;
    private GameObject content;
    private SpriteRenderer overlay;
    private SpriteRenderer panelRenderer;
    private Texture2D panelTexture;
    private Sprite panelSprite;
    private int selectedIndex;
    private int hoveredIndex = -1;
    private Vector2 lastMouseScreen;
    private bool hasMouseSample;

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
        overlay.color = new Color(0f, 0f, 0f, 0.68f);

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

        // Saat player mati / Game Over tampil, jeda tidak boleh dibuka.
        if (GameOverUI.IsOpen || (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead))
        {
            if (IsOpen) ForceClose();
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        // Kalau menu buff terbuka, Esc menutup menu buff dulu (tidak menumpuk).
        if (BuffMenuUI.IsOpen)
        {
            var escWhileBuff = keyboard[toggleKey];
            if (escWhileBuff != null && escWhileBuff.wasPressedThisFrame && BuffMenuUI.Instance != null)
                BuffMenuUI.Instance.Close();
            return;
        }

        if (!IsOpen)
        {
            var openKey = keyboard[toggleKey];
            if (openKey != null && openKey.wasPressedThisFrame) Open();
            return;
        }

        HandleOpenInput(keyboard);
    }

    private void HandleOpenInput(Keyboard keyboard)
    {
        if (keyboard[toggleKey].wasPressedThisFrame)
        {
            Close();
            return;
        }

        UpdateHover();

        bool up = keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame;
        bool down = keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame;

        if (up) Select(selectedIndex - 1);
        else if (down) Select(selectedIndex + 1);

        bool confirm =
            keyboard.enterKey.wasPressedThisFrame ||
            keyboard.numpadEnterKey.wasPressedThisFrame ||
            keyboard.spaceKey.wasPressedThisFrame;

        if (confirm)
        {
            Activate(selectedIndex);
            return;
        }

        if (hoveredIndex >= 0 && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            Activate(hoveredIndex);
    }

    private void UpdateHover()
    {
        var mouse = Mouse.current;
        if (mouse == null || cam == null || panelRenderer == null)
        {
            hoveredIndex = -1;
            return;
        }

        Vector2 screen = mouse.position.ReadValue();

        // Hanya perbarui kalau mouse benar-benar bergerak, supaya navigasi
        // keyboard tidak "ditarik" balik oleh kursor yang diam.
        if (hasMouseSample && (screen - lastMouseScreen).sqrMagnitude < 0.01f) return;

        lastMouseScreen = screen;
        hasMouseSample = true;

        float depth = Mathf.Abs(cam.transform.position.z);
        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));

        Vector3 center = panelRenderer.transform.position;
        float px = (world.x - center.x) * pixelsPerUnit + PanelWidth * 0.5f;
        float py = (world.y - center.y) * pixelsPerUnit + PanelHeight * 0.5f;

        hoveredIndex = -1;

        for (int i = 0; i < Labels.Length; i++)
        {
            int rowY = ButtonTopY - i * ButtonPitch;
            bool inside =
                px >= RowLeft &&
                px <= PanelWidth - RowRightMargin &&
                py >= rowY - 6 &&
                py <= rowY + 16;

            if (!inside) continue;

            hoveredIndex = i;
            if (i != selectedIndex) Select(i);
            break;
        }
    }

    public void Open()
    {
        if (IsOpen) return;

        IsOpen = true;
        GameAudio.Play("ui_pause_open");
        selectedIndex = 0;
        hoveredIndex = -1;
        hasMouseSample = false;
        Time.timeScale = 0f;

        Draw();
        if (content != null) content.SetActive(true);
        UpdateOverlaySize();
    }

    public void Close(bool restoreTimeScale = true)
    {
        if (!IsOpen) return;

        IsOpen = false;
        hoveredIndex = -1;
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

    private void Select(int index)
    {
        int count = Labels.Length;
        int wrapped = ((index % count) + count) % count;
        if (wrapped == selectedIndex) return;

        selectedIndex = wrapped;
        GameAudio.Play("ui_tick");
        Draw();
    }

    private void Activate(int index)
    {
        switch (index)
        {
            case 0:
                Close();
                break;
            case 1:
                RestartRun();
                break;
            case 2:
                ReturnToMenu();
                break;
        }
    }

    private void RestartRun()
    {
        IsOpen = false;
        hoveredIndex = -1;
        if (content != null) content.SetActive(false);

        // Scene baru akan menjalankan bootstrap yang juga mengembalikan timeScale.
        Time.timeScale = 1f;

        var scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
        else SceneManager.LoadScene(scene.name);
    }

    private void ReturnToMenu()
    {
        // Kalau scene menu belum terdaftar, menu jeda tetap terbuka dan game
        // tetap berhenti supaya tidak ada state yang setengah jalan.
        if (!SceneFlow.LoadMainMenu()) return;

        Close();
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

        PixelFont.DrawCentered(surface, "JEDA", PanelWidth / 2, TitleY, PixelPalette.Gold, 3, true);

        int phase = 1;
        int maxPhase = 10;
        int kills = 0;

        var progress = RunProgress.Instance;
        if (progress != null)
        {
            phase = progress.Phase;
            maxPhase = progress.MaxPhase;
            kills = progress.TotalKills;
        }

        int level = 1;
        var playerLevel = PlayerLevel.Instance;
        if (playerLevel != null) level = playerLevel.Level;

        int coins = 0;
        var wallet = CoinWallet.Instance;
        if (wallet != null) coins = wallet.Coins;

        DrawStatRow(surface, "FASE " + phase + "/" + maxPhase, "LV " + level, StatY1);
        DrawStatRow(surface, "KILL " + kills, "KOIN " + coins, StatY2);

        surface.Fill(12, StatsDividerY, PanelWidth - 24, 1, DividerColor);
        surface.Fill(12, ButtonsDividerY, PanelWidth - 24, 1, DividerColor);
        surface.Fill(12, HintDividerY, PanelWidth - 24, 1, DividerColor);

        DrawButtons(surface);

        PixelFont.DrawCentered(surface, "ENTER = PILIH", PanelWidth / 2, HintY, DimText, 1);

        ApplySurface(surface);
    }

    private void DrawButtons(PixelSurface surface)
    {
        for (int i = 0; i < Labels.Length; i++)
        {
            int rowY = ButtonTopY - i * ButtonPitch;
            bool selected = i == selectedIndex;

            if (selected)
            {
                surface.Fill(RowLeft, rowY - 6, PanelWidth - RowLeft - RowRightMargin, RowHeight, PixelPalette.PanelLight);
                DrawChevron(surface, ChevronX, rowY + 3, PixelPalette.Gold);
            }

            PixelFont.Draw(surface, Labels[i], RowTextX, rowY, selected ? PixelPalette.Gold : DimText, RowTextScale);

            if (i == 0)
            {
                int keyX = PanelWidth - RowRightMargin - EscKeyWidth;
                DrawEscKeycap(surface, keyX, rowY - 3, selected);
            }
        }
    }

    /// <summary>Ikon keycap tombol Esc di sisi kanan baris LANJUTKAN.</summary>
    private static void DrawEscKeycap(PixelSurface surface, int x, int y, bool selected)
    {
        Color32 fill = selected ? PixelPalette.PanelLight : PixelPalette.Panel;
        Color32 border = selected ? PixelPalette.Gold : new Color32(120, 104, 80, 255);
        Color32 textColor = selected ? PixelPalette.Gold : DimText;

        surface.Fill(x, y, EscKeyWidth, EscKeyHeight, fill);
        surface.Frame(x, y, EscKeyWidth, EscKeyHeight, border);

        int textWidth = PixelFont.Measure("ESC", RowTextScale);
        int textX = x + (EscKeyWidth - textWidth) / 2;
        int textY = y + (EscKeyHeight - PixelFont.MeasureHeight(RowTextScale)) / 2;
        PixelFont.DrawShadowed(surface, "ESC", textX, textY,
            textColor, PixelPalette.TextShadow, RowTextScale);
    }

    /// <summary>Panah kecil ">" 3x5 px sebagai penanda baris terpilih.</summary>
    private static void DrawChevron(PixelSurface surface, int x, int y, Color32 color)
    {
        surface.Px(x, y + 4, color);
        surface.Px(x + 1, y + 3, color);
        surface.Px(x + 2, y + 2, color);
        surface.Px(x + 1, y + 1, color);
        surface.Px(x, y, color);
    }

    private static void DrawStatRow(PixelSurface surface, string left, string right, int y)
    {
        PixelFont.Draw(surface, left, 14, y, PixelPalette.Text, 2);

        int width = PixelFont.Measure(right, 2);
        PixelFont.Draw(surface, right, PanelWidth - 14 - width, y, PixelPalette.Gold, 2);
    }

    private void ApplySurface(PixelSurface surface)
    {
        if (panelRenderer == null) return;

        if (panelTexture == null)
        {
            panelTexture = surface.ToTexture("PauseMenuTexture");
            panelSprite = PixelSurface.ToSprite(panelTexture, pixelsPerUnit, "PauseMenuSprite");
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
