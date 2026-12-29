using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Layar Game Over. Muncul otomatis setelah player mati (dengan jeda singkat),
/// menghentikan game, lalu menampilkan ringkasan run dan pilihan
/// Cobа Lagi / Menu Utama. Digambar procedural dengan gaya pixel yang sama.
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public static GameOverUI Instance { get; private set; }

    /// <summary>True saat layar Game Over sedang tampil.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>
    /// Reset state statis tiap masuk Play. Domain Reload bisa dimatikan
    /// (Enter Play Mode Options), jadi menu bisa tertinggal dari sesi lama.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        IsOpen = false;
    }

    [Header("Waktu")]
    [SerializeField, Min(0f)] private float showDelay = 1f;

    [Header("Tata Letak")]
    [SerializeField, Min(1f)] private float pixelsPerUnit = 26f;
    [SerializeField] private int sortingOrder = 300;

    private const int PanelWidth = 232;
    private const int PanelHeight = 180;

    private const int TitleY = 150;
    private const int StatsDividerY = 136;
    private const int StatY1 = 120;
    private const int StatY2 = 104;
    private const int RecordY = 97;
    private const int ButtonsDividerY = 89;
    private const int ButtonTopY = 69;
    private const int ButtonPitch = 24;
    private const int HintDividerY = 32;
    private const int HintY = 12;

    private const int RowLeft = 10;
    private const int RowRightMargin = 10;
    private const int RowHeight = 22;
    private const int RowTextX = 30;
    private const int RowTextScale = 2;
    private const int ChevronX = 17;

    private const int ButtonTopYThree = 72;
    private const int ButtonPitchThree = 19;

    private static readonly string[] DefaultLabels = { "COBA LAGI", "MENU UTAMA" };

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

    private PlayerHealth player;
    private RunProgress progress;
    private bool subscribed;
    private bool triggered;
    private bool victory;
    private bool submitted;
    private RunRecord.Result submitResult;
    private float recordAnimTimer;

    private string[] labels = DefaultLabels;
    private int currentArenaIndex;
    private int nextArenaIndex = -1;
    private bool arenaUnlockedThisVictory;
    private string unlockedArenaName = "";

    private void Awake()
    {
        Instance = this;
        IsOpen = false;
        labels = DefaultLabels;

        cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        BuildContent();
        if (content != null) content.SetActive(false);
    }

    private void Start()
    {
        player = PlayerHealth.Instance;
        if (player == null) player = FindAnyObjectByType<PlayerHealth>();

        if (player == null) return;

        player.Died += OnPlayerDied;
        subscribed = true;

        // Jaga-jaga kalau layar ini dibuat setelah player sudah mati.
        if (player.IsDead) OnPlayerDied();

        progress = RunProgress.Instance;
        if (progress != null) progress.RunCompleted += OnRunCompleted;
    }

    private void OnRunCompleted()
    {
        // Kalau player sudah mati, layar Game Over yang menang.
        if (player != null && player.IsDead) return;
        ShowVictory();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (subscribed && player != null) player.Died -= OnPlayerDied;
        if (progress != null) progress.RunCompleted -= OnRunCompleted;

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
        overlay.color = new Color(0.1f, 0f, 0f, 0.72f);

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

    private void OnPlayerDied()
    {
        if (triggered) return;

        triggered = true;
        StartCoroutine(ShowAfterDelay());
    }

    private IEnumerator ShowAfterDelay()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, showDelay));
        Show();
    }

    public void Show()
    {
        ShowInternal(false);
    }

    /// <summary>Tampilkan layar kemenangan (setelah boss fase 10 kalah).</summary>
    public void ShowVictory()
    {
        // Kalau player sudah mati lebih dulu, layar Game Over yang menang.
        if (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead) return;
        ShowInternal(true);
    }

    private void ShowInternal(bool victory)
    {
        if (IsOpen) return;

        // Semua overlay lain menyingkir; layar akhir yang paling atas.
        if (PauseMenuUI.Instance != null) PauseMenuUI.Instance.ForceClose();
        if (BuffMenuUI.Instance != null) BuffMenuUI.Instance.ForceClose();
        if (LevelUpUI.Instance != null) LevelUpUI.Instance.ForceClose();

        this.victory = victory;
        labels = DefaultLabels;
        nextArenaIndex = -1;
        arenaUnlockedThisVictory = false;
        unlockedArenaName = "";
        currentArenaIndex = ArenaCatalog.Get(LoadoutSelection.ArenaIndex).Index;

        // Catat rekor run ini sekali saja (rekor utama: fase tertinggi).
        if (!submitted)
        {
            submitted = true;
            submitResult = RunRecord.Submit(
                CurrentPhase(),
                CurrentKills(),
                CurrentLevel(),
                CurrentEarnedCoins(),
                victory);

            // Kemenangan membuka arena berikutnya secara permanen.
            if (victory)
                PrepareArenaVictory();
        }

        if (overlay != null)
            overlay.color = victory
                ? new Color(0.12f, 0.09f, 0f, 0.7f)
                : new Color(0.1f, 0f, 0f, 0.72f);

        IsOpen = true;
        GameAudio.Play(victory ? "game_win" : "game_lose");
        recordAnimTimer = 0f;
        selectedIndex = 0;
        hoveredIndex = -1;
        hasMouseSample = false;
        Time.timeScale = 0f;

        Draw();
        if (content != null) content.SetActive(true);
        UpdateOverlaySize();
    }

    private void PrepareArenaVictory()
    {
        ArenaDefinition current = ArenaCatalog.Get(currentArenaIndex);
        ArenaDefinition next;
        if (!ArenaCatalog.TryGetNext(current, out next)) return;

        nextArenaIndex = next.Index;
        bool wasUnlocked = PlayerUnlocks.IsArenaUnlocked(next.Index);
        PlayerUnlocks.UnlockArena(next.Index);

        if (!wasUnlocked)
        {
            arenaUnlockedThisVictory = true;
            unlockedArenaName = next.DisplayName;
        }

        if (PlayerUnlocks.IsArenaUnlocked(next.Index))
        {
            labels = new[]
            {
                "LANJUT " + next.DisplayName,
                "COBA LAGI",
                "MENU UTAMA"
            };
        }
    }

    private int ButtonRowY(int index)
    {
        return labels.Length >= 3
            ? ButtonTopYThree - index * ButtonPitchThree
            : ButtonTopY - index * ButtonPitch;
    }

    private bool HasThreeButtons => labels.Length >= 3;

    private void Update()
    {
        if (!IsOpen) return;

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        HandleInput(keyboard);

        // Badge REKOR BARU! berkedip: gambar ulang berkala (waktu berhenti
        // saat layar tampil, jadi pakai waktu realtime).
        if (submitResult.AnyRecord)
        {
            recordAnimTimer += Time.unscaledDeltaTime;
            if (recordAnimTimer >= 0.25f)
            {
                recordAnimTimer = 0f;
                Draw();
            }
        }
    }

    private void HandleInput(Keyboard keyboard)
    {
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

        // Hanya perbarui kalau mouse bergerak, supaya navigasi keyboard
        // tidak ditarik balik oleh kursor yang diam.
        if (hasMouseSample && (screen - lastMouseScreen).sqrMagnitude < 0.01f) return;

        lastMouseScreen = screen;
        hasMouseSample = true;

        float depth = Mathf.Abs(cam.transform.position.z);
        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));

        Vector3 center = panelRenderer.transform.position;
        float px = (world.x - center.x) * pixelsPerUnit + PanelWidth * 0.5f;
        float py = (world.y - center.y) * pixelsPerUnit + PanelHeight * 0.5f;

        hoveredIndex = -1;

        for (int i = 0; i < labels.Length; i++)
        {
            int rowY = ButtonRowY(i);
            bool inside =
                px >= RowLeft &&
                px <= PanelWidth - RowRightMargin &&
                py >= rowY - (HasThreeButtons ? 5 : 6) &&
                py <= rowY + (HasThreeButtons ? 15 : 16);

            if (!inside) continue;

            hoveredIndex = i;
            if (i != selectedIndex) Select(i);
            break;
        }
    }

    private void Select(int index)
    {
        int count = labels.Length;
        int wrapped = ((index % count) + count) % count;
        if (wrapped == selectedIndex) return;

        selectedIndex = wrapped;
        Draw();
    }

    private void Activate(int index)
    {
        if (victory && nextArenaIndex >= 0 && labels.Length >= 3)
        {
            switch (index)
            {
                case 0:
                    // Lanjut ke arena berikutnya sebagai run baru (build reset).
                    LoadoutSelection.ArenaIndex = nextArenaIndex;
                    RestartRun();
                    break;
                case 1:
                    RestartRun();
                    break;
                case 2:
                    ReturnToMenu();
                    break;
            }
            return;
        }

        switch (index)
        {
            case 0:
                RestartRun();
                break;
            case 1:
                ReturnToMenu();
                break;
        }
    }

    private void RestartRun()
    {
        IsOpen = false;
        hoveredIndex = -1;
        if (content != null) content.SetActive(false);

        // Scene baru menjalankan bootstrap yang juga mengembalikan timeScale.
        Time.timeScale = 1f;

        var scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
        else SceneManager.LoadScene(scene.name);
    }

    private void ReturnToMenu()
    {
        // Kalau scene menu belum terdaftar, biarkan layar Game Over tetap tampil
        // supaya pemain tidak terjebak di run yang sudah selesai.
        if (!SceneFlow.LoadMainMenu()) return;

        IsOpen = false;
        hoveredIndex = -1;
        if (content != null) content.SetActive(false);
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

        PixelFont.DrawCentered(surface, victory ? "MENANG" : "GAME OVER", PanelWidth / 2, TitleY,
            victory ? PixelPalette.Gold : PixelPalette.RedLight, 3, true);

        int phase = CurrentPhase();
        int maxPhase = RunProgress.Instance != null ? RunProgress.Instance.MaxPhase : 10;
        int kills = CurrentKills();
        int level = CurrentLevel();
        int earned = CurrentEarnedCoins();

        DrawStatRow(surface, "FASE " + phase + "/" + maxPhase, "KILL " + kills, StatY1);
        DrawStatRow(surface, "LV " + level, "KOIN +" + earned, StatY2);

        DrawRecordLine(surface);

        surface.Fill(12, StatsDividerY, PanelWidth - 24, 1, DividerColor);
        surface.Fill(12, ButtonsDividerY, PanelWidth - 24, 1, DividerColor);

        int hintDividerY = HasThreeButtons ? 20 : HintDividerY;
        int hintY = HasThreeButtons ? 6 : HintY;
        surface.Fill(12, hintDividerY, PanelWidth - 24, 1, DividerColor);

        DrawButtons(surface);

        PixelFont.DrawCentered(surface, "ENTER = PILIH", PanelWidth / 2, hintY, DimText, 1);

        ApplySurface(surface);
    }

    /// <summary>Baris rekor permanen; badge REKOR BARU! berkedip kalau run ini mencetak rekor.</summary>
    private void DrawRecordLine(PixelSurface surface)
    {
        string text;
        Color32 color;

        if (victory && arenaUnlockedThisVictory)
        {
            // Pengumuman unlock lebih penting daripada angka rekor.
            text = unlockedArenaName + " TERBUKA!";
            bool on = Mathf.Sin(Time.realtimeSinceStartup * 5f) > -0.2f;
            color = on ? PixelPalette.Gold : PixelPalette.RedLight;
            PixelFont.DrawCentered(surface, text, PanelWidth / 2, RecordY, color, 1);
            return;
        }

        if (victory)
        {
            // Arena terakhir (belum ada arena berikutnya): tandai tamat.
            text = nextArenaIndex < 0
                ? ArenaCatalog.Get(currentArenaIndex).DisplayName + " TAMAT! MENANG " + RunRecord.Wins + " KALI"
                : "MENANG " + RunRecord.Wins + " KALI";
            color = PixelPalette.Gold;
        }
        else
        {
            text = "REKOR FASE " + RunRecord.BestPhase + "  KILL " + RunRecord.BestKills;
            color = DimText;
        }

        if (submitResult.AnyRecord && !victory)
        {
            // Badge singkat supaya baris tetap muat di panel; detail rekor
            // (fase/kill) sudah terbaca dari baris statistik di atasnya.
            text = victory
                ? "REKOR BARU! MENANG " + RunRecord.Wins + " KALI"
                : "REKOR BARU! FASE " + RunRecord.BestPhase;

            // Berkedip pelan supaya badge terasa seperti pencapaian.
            bool on = Mathf.Sin(Time.realtimeSinceStartup * 5f) > -0.2f;
            color = on ? PixelPalette.Gold : PixelPalette.RedLight;
        }

        PixelFont.DrawCentered(surface, text, PanelWidth / 2, RecordY, color, 1);
    }

    private static int CurrentPhase()
    {
        return RunProgress.Instance != null ? RunProgress.Instance.Phase : 1;
    }

    private static int CurrentKills()
    {
        return RunProgress.Instance != null ? RunProgress.Instance.TotalKills : 0;
    }

    private static int CurrentLevel()
    {
        return PlayerLevel.Instance != null ? PlayerLevel.Instance.Level : 1;
    }

    private static int CurrentEarnedCoins()
    {
        return CoinWallet.Instance != null ? CoinWallet.Instance.EarnedThisRun : 0;
    }

    private void DrawButtons(PixelSurface surface)
    {
        for (int i = 0; i < labels.Length; i++)
        {
            int rowY = ButtonRowY(i);
            bool selected = i == selectedIndex;

            if (selected)
            {
                int boxY = rowY - (HasThreeButtons ? 4 : 6);
                int boxHeight = HasThreeButtons ? 18 : RowHeight;
                surface.Fill(RowLeft, boxY, PanelWidth - RowLeft - RowRightMargin, boxHeight, PixelPalette.PanelLight);
                DrawChevron(surface, ChevronX, rowY + 3, PixelPalette.Gold);
            }

            PixelFont.Draw(surface, labels[i], RowTextX, rowY, selected ? PixelPalette.Gold : DimText, RowTextScale);
        }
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
            panelTexture = surface.ToTexture("GameOverTexture");
            panelSprite = PixelSurface.ToSprite(panelTexture, pixelsPerUnit, "GameOverSprite");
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
