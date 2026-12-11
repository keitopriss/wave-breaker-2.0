using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Layar judul + Cara Main + Character Selection + Weapon Selection.
/// Gaya visual mengikuti 20 Minutes Till Dawn: latar gelap penuh tanpa kotak
/// panel, judul merah bertumpuk, bulan sabit di item terpilih, deretan
/// lingkaran untuk pilihan, portrait besar di kanan, dan bar bawah
/// KEMBALI / LANJUT.
///
/// Karakter/senjata terkunci menampilkan harga; tombol bawah berubah jadi
/// BELI kalau koin cukup. Koin dipotong lewat CoinWallet.TrySpendSavedCoins
/// dan unlock disimpan permanen di PlayerPrefs (PlayerUnlocks).
///
/// Semua digambar procedural dengan PixelFont/PixelSurface. Layar dianimasikan
/// (judul naik-turun, baris muncul bertahap, labu berkedip, transisi fade).
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    private enum MenuScreen
    {
        Title,
        HowTo,
        Character,
        Weapon
    }

    private enum Transition
    {
        None,
        Out,
        In
    }

    [Header("Tata Letak")]
    [SerializeField, Min(1f)] private float pixelsPerUnit = 24f;
    [SerializeField] private int sortingOrder = 500;

    [Header("Potret Karakter")]
    [Tooltip("Sprite asli karakter (idle_down_0). Diisi otomatis oleh " +
             "Tools > Wave Breaker > Setup Main Menu.")]
    [SerializeField] private Sprite jakePortrait;

    [Tooltip("Sprite Valentine (valentine_idle_down_0) dari Resources/Valentine. " +
             "Dipakai untuk potret besar dan ikon Valentine di menu.")]
    [SerializeField] private Sprite valentinePortrait;

    [Header("Model Title Screen")]
    [Tooltip("Ilustrasi khusus Jake untuk layar MULAI (Resources/Menu/jake_title).")]
    [SerializeField] private Sprite titleJake;

    [Tooltip("Ilustrasi khusus Valentine untuk layar MULAI (Resources/Menu/valentine_title).")]
    [SerializeField] private Sprite titleValentine;

    private const int PanelWidth = 360;
    private const int PanelHeight = 200;

    // Judul
    private const int TitleTopY = 146;
    private const int TitleBottomY = 110;
    private const int SubtitleY = 96;
    private const int MenuFirstY = 68;
    private const int MenuPitch = 24;

    // Layar selection
    private const int InfoTopY = 152;
    private const int InfoPitch = 11;
    private const int CircleCenterY = 74;
    private const int CircleRadius = 13;
    private const int CircleRingRadius = 14;
    private const int CircleFirstX = 34;
    private const int CirclePitch = 54;
    private const int NoticeY = 44;

    private const int PortraitCenterX = 268;
    private const int PortraitCenterY = 106;
    private const int PortraitHeight = 136;
    private const int IconHeight = 20;

    // Duo model di layar judul: Jake kiri, Valentine kanan, mengapit judul.
    private const int TitleJakeCenterX = 46;
    private const int TitleValentineCenterX = 314;
    private const int TitleModelCenterY = 90;
    private const int TitleModelHeight = 100;

    private const int BarHeight = 30;
    private const int NavButtonWidth = 84;
    private const int NavButtonHeight = 16;
    private const int NavButtonY = 7;
    private const int NavButtonMargin = 18;

    private const float TransitionOutTime = 0.14f;
    private const float TransitionInTime = 0.20f;
    private const float TransitionSlideAmount = 26f;
    private const float NoticeDuration = 1.8f;
    private const float CoinFlashTime = 0.3f;

    private static readonly string[] TitleLabels = { "MULAI", "CARA MAIN", "KELUAR" };
    private static readonly string[] CharacterNames = { "JAKE", "VALENTINE", "RANGER" };
    private static readonly string[] WeaponNames = { "PISTOL", "SHOTGUN", "RIFLE" };

    /// <summary>Harga koin. 0 = gratis/bawaan, -1 = belum tersedia.</summary>
    private static readonly int[] CharacterPrices = { 0, 2000, -1 };
    private static readonly int[] WeaponPrices = { 0, 1000, 1500 };

    private static readonly string[][] CharacterInfo =
    {
        new[] { "TANPA SKILL", "HP 100", "GERAK 8 ARAH", "PISTOL BAWAAN" },
        new[] { "ARWAH PENYERANG", "KILL = ARWAH HANTU", "ARWAH 1 HIT MUSUH", "PISTOL BAWAAN" },
        new string[0]
    };

    private static readonly string[][] WeaponInfo =
    {
        new[] { "AKURAT TANPA BATAS PELURU", "DAMAGE 1", "TEMBAK 4.5 PER DETIK", "MAX AMMO 6", "RELOAD 1.5 DETIK" },
        new[] { "SEBAR 6 PELURU", "DAMAGE 1 PER PELURU", "TEMBAK 1.3 PER DETIK", "MAX AMMO 4", "RELOAD 2 DETIK" },
        new[] { "TEMBAK CEPAT", "DAMAGE 1", "TEMBAK 10 PER DETIK", "MAX AMMO 15", "RELOAD 1.7 DETIK" }
    };

    private const string LockedInfo = "BELUM TERBUKA";
    private const string ComingSoon = "SEGERA HADIR";

    // Palet mengikuti referensi: latar nyaris hitam-ungu, aksen merah + krem.
    // Palet diselaraskan dengan menu jeda/tab (PixelPalette): panel
    // cokelat-hitam hangat, emas untuk keadaan terpilih.
    private static readonly Color32 BackdropColor = new Color32(26, 21, 19, 255);
    private static readonly Color32 BarColor = new Color32(22, 18, 16, 255);
    private static readonly Color32 MutedRed = new Color32(214, 48, 42, 255);
    private static readonly Color32 Cream = new Color32(246, 232, 200, 255);
    private static readonly Color32 DimText = new Color32(190, 176, 152, 255);
    private static readonly Color32 DividerColor = new Color32(90, 72, 50, 190);
    private static readonly Color32 DimBorder = new Color32(120, 104, 80, 255);
    private static readonly Color32 CardBack = new Color32(26, 21, 19, 255);
    private static readonly Color32 CardBackSelected = new Color32(48, 38, 32, 255);
    private static readonly Color32 TreeColor = new Color32(30, 50, 58, 255);
    private static readonly Color32 TreeDark = new Color32(22, 36, 42, 255);
    private static readonly Color32 ErrorRed = new Color32(214, 48, 42, 255);

    private Camera cam;
    private GameObject content;
    private SpriteRenderer panelRenderer;
    private Texture2D panelTexture;
    private Sprite panelSprite;
    private SpriteRenderer portraitRenderer;
    private SpriteRenderer titleJakeRenderer;
    private SpriteRenderer titleValentineRenderer;
    private SpriteRenderer[] characterIcons;
    private PixelSurface surface;

    private MenuScreen screen = MenuScreen.Title;
    private bool[] characterUnlocked;
    private bool[] weaponUnlocked;

    private int titleIndex;
    private int characterIndex;
    private int weaponIndex;

    private bool hoverBack;
    private bool hoverNext;

    private Vector2 lastMouseScreen;
    private bool hasMouseSample;
    private float lastAspect;

    private float clock;
    private float screenShownAt;
    private float noticeTimer;
    private float coinFlashTimer;
    private string notice;

    private Transition transition;
    private MenuScreen pendingScreen;
    private bool startRunAfterFade;
    private float transitionTimer;

    private void Awake()
    {
        Time.timeScale = 1f;

        cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        characterIndex = Mathf.Clamp(LoadoutSelection.CharacterIndex, 0, CharacterNames.Length - 1);
        weaponIndex = Mathf.Clamp(LoadoutSelection.WeaponIndex, 0, WeaponNames.Length - 1);

        BuildUnlockState();
        BuildContent();
        FitContent();
        if (cam != null) lastAspect = cam.aspect;
        Draw();
    }

    private void BuildUnlockState()
    {
        characterUnlocked = new bool[CharacterNames.Length];
        weaponUnlocked = new bool[WeaponNames.Length];

        for (int i = 0; i < characterUnlocked.Length; i++)
            characterUnlocked[i] = PlayerUnlocks.IsCharacterUnlocked(i);

        for (int i = 0; i < weaponUnlocked.Length; i++)
            weaponUnlocked[i] = PlayerUnlocks.IsWeaponUnlocked(i);
    }

    /// <summary>
    /// Menskalakan menu supaya memenuhi layar tanpa terpotong. Warna latar menu
    /// sama dengan background kamera, jadi sisa ruang di pinggir tak terlihat.
    /// </summary>
    private void FitContent()
    {
        if (cam == null || !cam.orthographic || content == null) return;

        float viewHeight = cam.orthographicSize * 2f;
        float viewWidth = viewHeight * cam.aspect;
        float menuHeight = PanelHeight / pixelsPerUnit;
        float menuWidth = PanelWidth / pixelsPerUnit;

        float fit = Mathf.Min(viewHeight / menuHeight, viewWidth / menuWidth);
        if (fit <= 0.01f) return;

        content.transform.localScale = new Vector3(fit, fit, 1f);
    }

    private void OnDestroy()
    {
        if (panelSprite != null) Destroy(panelSprite);
        if (panelTexture != null) Destroy(panelTexture);
    }

    private void BuildContent()
    {
        content = new GameObject("Content");
        content.transform.SetParent(transform, false);

        panelRenderer = CreateRenderer("Panel", sortingOrder, content.transform);

        // Harus di depan near clip plane kamera (sama seperti menu lain).
        panelRenderer.transform.localPosition = new Vector3(0f, 0f, 1.2f);

        // Potret karakter memakai sprite asli, digambar di atas panel.
        portraitRenderer = CreateRenderer("CharacterPortrait", sortingOrder + 1, content.transform);
        portraitRenderer.enabled = false;

        // Duo model ilustrasi khusus di layar judul (MULAI).
        titleJakeRenderer = CreateRenderer("TitleJake", sortingOrder + 1, content.transform);
        titleJakeRenderer.enabled = false;
        titleValentineRenderer = CreateRenderer("TitleValentine", sortingOrder + 1, content.transform);
        titleValentineRenderer.enabled = false;

        // Ikon mini tiap karakter di lingkaran pilihan.
        characterIcons = new SpriteRenderer[CharacterNames.Length];
        for (int i = 0; i < characterIcons.Length; i++)
        {
            characterIcons[i] = CreateRenderer("CharacterIcon" + i, sortingOrder + 2, content.transform);
            characterIcons[i].enabled = false;
        }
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
        clock += Time.unscaledDeltaTime;
        if (noticeTimer > 0f) noticeTimer = Mathf.Max(0f, noticeTimer - Time.unscaledDeltaTime);
        if (coinFlashTimer > 0f) coinFlashTimer = Mathf.Max(0f, coinFlashTimer - Time.unscaledDeltaTime);

        if (cam != null && !Mathf.Approximately(cam.aspect, lastAspect))
        {
            lastAspect = cam.aspect;
            FitContent();
        }

        if (AdvanceTransition()) return;

        if (transition == Transition.None)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !HandleKeyboard(keyboard)) HandleMouse();
        }

        Draw();
    }

    private bool AdvanceTransition()
    {
        if (transition == Transition.None) return false;

        transitionTimer += Time.unscaledDeltaTime;

        if (transition == Transition.Out)
        {
            if (transitionTimer < TransitionOutTime) return false;

            if (startRunAfterFade)
            {
                startRunAfterFade = false;
                if (SceneFlow.StartRun()) return true;

                // Scene gameplay tidak bisa dimuat: munculkan lagi menu.
                transition = Transition.In;
                transitionTimer = 0f;
                return false;
            }

            screen = pendingScreen;
            screenShownAt = clock;
            hoverBack = false;
            hoverNext = false;
            hasMouseSample = false;
            notice = null;
            noticeTimer = 0f;
            transition = Transition.In;
            transitionTimer = 0f;
            return false;
        }

        if (transitionTimer >= TransitionInTime)
        {
            transition = Transition.None;
            transitionTimer = 0f;
        }

        return false;
    }

    private float TransitionAlpha
    {
        get
        {
            switch (transition)
            {
                case Transition.Out:
                    return 1f - Mathf.Clamp01(transitionTimer / TransitionOutTime);
                case Transition.In:
                    return Mathf.Clamp01(transitionTimer / TransitionInTime);
                default:
                    return 1f;
            }
        }
    }

    private float TransitionSlidePixels
    {
        get
        {
            switch (transition)
            {
                case Transition.Out:
                    return -TransitionSlideAmount * Mathf.Clamp01(transitionTimer / TransitionOutTime);
                case Transition.In:
                    return TransitionSlideAmount * (1f - Mathf.Clamp01(transitionTimer / TransitionInTime));
                default:
                    return 0f;
            }
        }
    }

    private bool HandleKeyboard(Keyboard keyboard)
    {
        bool up = keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame;
        bool down = keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame;
        bool left = keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame;
        bool right = keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame;

        bool confirm =
            keyboard.enterKey.wasPressedThisFrame ||
            keyboard.numpadEnterKey.wasPressedThisFrame ||
            keyboard.spaceKey.wasPressedThisFrame;

        bool back =
            keyboard.escapeKey.wasPressedThisFrame ||
            keyboard.backspaceKey.wasPressedThisFrame;

        switch (screen)
        {
            case MenuScreen.Title:
                if (up || down)
                {
                    titleIndex = Wrap(titleIndex + (up ? -1 : 1), TitleLabels.Length);
                    return true;
                }

                if (confirm)
                {
                    ActivateTitle(titleIndex);
                    return true;
                }
                break;

            case MenuScreen.HowTo:
                if (confirm || back)
                {
                    GoTo(MenuScreen.Title);
                    return true;
                }
                break;

            case MenuScreen.Character:
                if (left || right)
                {
                    characterIndex = Wrap(characterIndex + (left ? -1 : 1), CharacterNames.Length);
                    noticeTimer = 0f;
                    return true;
                }

                if (confirm)
                {
                    ConfirmSelection(true);
                    return true;
                }

                if (back)
                {
                    GoTo(MenuScreen.Title);
                    return true;
                }
                break;

            case MenuScreen.Weapon:
                if (left || right)
                {
                    weaponIndex = Wrap(weaponIndex + (left ? -1 : 1), WeaponNames.Length);
                    noticeTimer = 0f;
                    return true;
                }

                if (confirm)
                {
                    ConfirmSelection(false);
                    return true;
                }

                if (back)
                {
                    GoTo(MenuScreen.Character);
                    return true;
                }
                break;
        }

        return false;
    }

    private void HandleMouse()
    {
        var mouse = Mouse.current;
        if (mouse == null || cam == null || panelRenderer == null) return;

        Vector2 screenPosition = mouse.position.ReadValue();

        // Hanya perbarui hover kalau mouse benar-benar bergerak, supaya
        // navigasi keyboard tidak ditarik balik oleh kursor yang diam.
        if (!hasMouseSample || (screenPosition - lastMouseScreen).sqrMagnitude >= 0.01f)
        {
            lastMouseScreen = screenPosition;
            hasMouseSample = true;
            UpdateHover(ToSurface(screenPosition));
        }

        if (mouse.leftButton.wasPressedThisFrame)
            ClickAt(ToSurface(screenPosition));
    }

    private Vector2Int ToSurface(Vector2 screenPosition)
    {
        float depth = Mathf.Abs(cam.transform.position.z);
        Vector3 world = cam.ScreenToWorldPoint(
            new Vector3(screenPosition.x, screenPosition.y, depth));

        Vector3 center = panelRenderer.transform.position;
        float fit = content != null ? Mathf.Abs(content.transform.localScale.x) : 1f;
        if (fit <= 0.0001f) fit = 1f;

        int px = Mathf.FloorToInt((world.x - center.x) / fit * pixelsPerUnit + PanelWidth * 0.5f);
        int py = Mathf.FloorToInt((world.y - center.y) / fit * pixelsPerUnit + PanelHeight * 0.5f);
        return new Vector2Int(px, py);
    }

    /// <summary>Konversi koordinat piksel surface ke local position konten.</summary>
    private Vector3 SurfaceToLocal(int px, int py)
    {
        float x = (px - PanelWidth * 0.5f) / pixelsPerUnit;
        float y = (py - PanelHeight * 0.5f) / pixelsPerUnit;
        float z = panelRenderer != null ? panelRenderer.transform.localPosition.z : 1.2f;
        return new Vector3(x, y, z);
    }

    private void UpdateHover(Vector2Int point)
    {
        switch (screen)
        {
            case MenuScreen.Title:
                for (int i = 0; i < TitleLabels.Length; i++)
                {
                    if (!TitleRowRect(i).Contains(point)) continue;
                    if (titleIndex != i) titleIndex = i;
                    break;
                }
                break;

            case MenuScreen.HowTo:
                hoverBack = BackNavRect().Contains(point);
                break;

            case MenuScreen.Character:
                for (int i = 0; i < CharacterNames.Length; i++)
                {
                    if (!CircleHitRect(i).Contains(point)) continue;
                    if (characterIndex != i)
                    {
                        characterIndex = i;
                        noticeTimer = 0f;
                    }
                    break;
                }

                UpdateNavHover(point);
                break;

            case MenuScreen.Weapon:
                for (int i = 0; i < WeaponNames.Length; i++)
                {
                    if (!CircleHitRect(i).Contains(point)) continue;
                    if (weaponIndex != i)
                    {
                        weaponIndex = i;
                        noticeTimer = 0f;
                    }
                    break;
                }

                UpdateNavHover(point);
                break;
        }
    }

    private void UpdateNavHover(Vector2Int point)
    {
        hoverBack = BackNavRect().Contains(point);
        hoverNext = NextNavRect().Contains(point);
    }

    private void ClickAt(Vector2Int point)
    {
        switch (screen)
        {
            case MenuScreen.Title:
                for (int i = 0; i < TitleLabels.Length; i++)
                {
                    if (!TitleRowRect(i).Contains(point)) continue;
                    ActivateTitle(i);
                    return;
                }
                break;

            case MenuScreen.HowTo:
                if (BackNavRect().Contains(point)) GoTo(MenuScreen.Title);
                break;

            case MenuScreen.Character:
                for (int i = 0; i < CharacterNames.Length; i++)
                {
                    if (!CircleHitRect(i).Contains(point)) continue;
                    if (characterIndex != i)
                    {
                        characterIndex = i;
                        noticeTimer = 0f;
                    }
                    return;
                }

                if (BackNavRect().Contains(point))
                {
                    GoTo(MenuScreen.Title);
                    return;
                }

                if (NextNavRect().Contains(point)) ConfirmSelection(true);
                break;

            case MenuScreen.Weapon:
                for (int i = 0; i < WeaponNames.Length; i++)
                {
                    if (!CircleHitRect(i).Contains(point)) continue;
                    if (weaponIndex != i)
                    {
                        weaponIndex = i;
                        noticeTimer = 0f;
                    }
                    return;
                }

                if (BackNavRect().Contains(point))
                {
                    GoTo(MenuScreen.Character);
                    return;
                }

                if (NextNavRect().Contains(point)) ConfirmSelection(false);
                break;
        }
    }

    private void ActivateTitle(int index)
    {
        switch (index)
        {
            case 0:
                GoTo(MenuScreen.Character);
                break;
            case 1:
                GoTo(MenuScreen.HowTo);
                break;
            case 2:
                SceneFlow.QuitGame();
                break;
        }
    }

    /// <summary>
    /// Lanjut kalau item sudah terbuka; kalau masih terkunci, coba beli dengan
    /// koin tersimpan. Koin kurang -> pesan, bukan pindah layar.
    /// </summary>
    private void ConfirmSelection(bool characters)
    {
        int index = characters ? characterIndex : weaponIndex;
        bool[] unlocked = characters ? characterUnlocked : weaponUnlocked;
        int[] prices = characters ? CharacterPrices : WeaponPrices;
        int price = prices[index];

        if (unlocked[index])
        {
            if (characters)
            {
                LoadoutSelection.CharacterIndex = index;
                GoTo(MenuScreen.Weapon);
            }
            else
            {
                LoadoutSelection.WeaponIndex = index;
                BeginRun();
            }
            return;
        }

        if (price <= 0)
        {
            ShowNotice(ComingSoon);
            return;
        }

        int coins = CoinWallet.ReadSavedCoins();
        if (coins < price)
        {
            ShowNotice("KOIN KURANG " + (price - coins) + " LAGI");
            return;
        }

        if (!CoinWallet.TrySpendSavedCoins(price))
        {
            ShowNotice("KOIN KURANG");
            return;
        }

        // Flash label koin seperti flash HUD fase saat fase naik.
        coinFlashTimer = CoinFlashTime;

        if (characters)
        {
            PlayerUnlocks.UnlockCharacter(index);
            characterUnlocked[index] = true;
            LoadoutSelection.CharacterIndex = index;
            GoTo(MenuScreen.Weapon);
        }
        else
        {
            PlayerUnlocks.UnlockWeapon(index);
            weaponUnlocked[index] = true;
            LoadoutSelection.WeaponIndex = index;
            BeginRun();
        }
    }

    private void ShowNotice(string text)
    {
        notice = text;
        noticeTimer = NoticeDuration;
    }

    private void GoTo(MenuScreen next)
    {
        if (transition != Transition.None || screen == next) return;

        pendingScreen = next;
        startRunAfterFade = false;
        transition = Transition.Out;
        transitionTimer = 0f;
    }

    private void BeginRun()
    {
        if (transition != Transition.None) return;

        startRunAfterFade = true;
        transition = Transition.Out;
        transitionTimer = 0f;
    }

    private void Draw()
    {
        if (surface == null) surface = new PixelSurface(PanelWidth, PanelHeight);
        surface.Clear(BackdropColor);

        switch (screen)
        {
            case MenuScreen.Title:
                DrawTitle(surface);
                break;
            case MenuScreen.HowTo:
                DrawHowTo(surface);
                break;
            case MenuScreen.Character:
                DrawSelection(surface, true);
                break;
            case MenuScreen.Weapon:
                DrawSelection(surface, false);
                break;
        }

        ApplySurface(surface);
        UpdatePortrait();
        ApplyTransitionVisuals();
    }

    private void ApplyTransitionVisuals()
    {
        if (panelRenderer == null) return;

        float alpha = TransitionAlpha;

        Color panelColor = panelRenderer.color;
        panelColor.a = alpha;
        panelRenderer.color = panelColor;

        if (portraitRenderer != null) SetRendererAlpha(portraitRenderer, alpha);
        if (titleJakeRenderer != null) SetRendererAlpha(titleJakeRenderer, alpha);
        if (titleValentineRenderer != null) SetRendererAlpha(titleValentineRenderer, alpha);

        if (characterIcons != null)
        {
            for (int i = 0; i < characterIcons.Length; i++)
                SetRendererAlpha(characterIcons[i], alpha);
        }

        if (content != null)
        {
            float offset = TransitionSlidePixels / pixelsPerUnit;
            content.transform.localPosition = new Vector3(offset, 0f, 0f);
        }
    }

    private static void SetRendererAlpha(SpriteRenderer renderer, float alpha)
    {
        if (renderer == null) return;

        Color color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }

    // ------------------------------------------------------------------
    // Layar judul
    // ------------------------------------------------------------------

    private void DrawTitle(PixelSurface surface)
    {
        DrawTitleDecor(surface);

        int bob = Mathf.RoundToInt(Mathf.Sin(clock * 1.7f) * 1.5f);

        PixelFont.DrawCentered(surface, "WAVE", PanelWidth / 2, TitleTopY + bob, PixelPalette.Red, 5, true);
        PixelFont.DrawCentered(surface, "BREAKER", PanelWidth / 2, TitleBottomY + bob, PixelPalette.Red, 5, true);
        PixelFont.DrawCentered(surface, "SURVIVAL ARENA", PanelWidth / 2, SubtitleY, DimText, 1, true);

        for (int i = 0; i < TitleLabels.Length; i++)
            DrawTitleRow(surface, i);

        DrawCoinLabel(surface);
    }

    private void DrawTitleRow(PixelSurface surface, int index)
    {
        int y = MenuFirstY - index * MenuPitch;
        bool selected = index == titleIndex;

        // Baris muncul bergantian setelah layar tampil.
        float elapsed = clock - screenShownAt;
        float reveal = Mathf.Clamp01((elapsed - index * 0.06f) / 0.16f);
        if (reveal <= 0f) return;

        y -= Mathf.RoundToInt((1f - reveal) * 7f);

        string label = TitleLabels[index];
        int width = PixelFont.Measure(label, 2);
        int leftX = PanelWidth / 2 - width / 2;

        if (selected)
        {
            // Dua bulan sabit mengapit item, seperti penanda di referensi.
            DrawCrescent(surface, leftX - 12, y + 5, 7, WithAlpha(PixelPalette.Gold, reveal), 1);
            DrawCrescent(surface, leftX + width + 12, y + 5, 7, WithAlpha(PixelPalette.Gold, reveal), -1);
        }

        PixelFont.DrawShadowed(surface, label, leftX, y,
            WithAlpha(selected ? PixelPalette.Gold : MutedRed, reveal), PixelPalette.TextShadow, 2);
    }

    /// <summary>Silhouette pinus + labu di sudut bawah, mengikuti referensi.</summary>
    private void DrawTitleDecor(PixelSurface surface)
    {
        // Pinus kecil di sudut ekstrem, sebagian tertutup model duo.
        DrawPine(surface, 10, 24, 36);
        DrawPine(surface, 350, 24, 36);

        // Bayangan tanah di bawah kaki kedua model supaya tidak melayang.
        DrawGroundShadow(surface, TitleJakeCenterX, 38, 28);
        DrawGroundShadow(surface, TitleValentineCenterX, 38, 32);

        // Labu kecil di dalam, mengapit baris menu bawah (tidak di bawah kaki).
        bool blink = Mathf.Repeat(clock + 1.3f, 5.4f) < 0.12f;

        DrawPumpkin(surface, 104, 12, 10, 8, blink);
        DrawPumpkin(surface, 256, 12, 10, 8, blink);
    }

    private static void DrawGroundShadow(PixelSurface surface, int cx, int cy, int radiusX)
    {
        var shadow = new Color32(16, 12, 26, 255);

        for (int dy = -2; dy <= 2; dy++)
        {
            int span = Mathf.RoundToInt(radiusX * (1f - Mathf.Abs(dy) * 0.22f));
            surface.Fill(cx - span, cy + dy, span * 2 + 1, 1, shadow);
        }
    }

    private static void DrawPine(PixelSurface surface, int cx, int baseY, int height)
    {
        int tierHeight = Mathf.Max(4, height / 3);
        int maxHalf = Mathf.Max(2, height / 4);

        for (int tier = 0; tier < 3; tier++)
        {
            int tierBase = baseY + tier * (tierHeight - 2);
            int half = Mathf.Max(2, maxHalf - tier * Mathf.Max(1, maxHalf / 3));

            for (int row = 0; row < tierHeight; row++)
            {
                int width = Mathf.RoundToInt(half * (1f - row / (float)tierHeight));
                surface.Fill(cx - width, tierBase + row, width * 2 + 1, 1, TreeColor);
            }
        }

        surface.Fill(cx - 1, baseY - 3, 2, Mathf.Max(3, height / 6), TreeDark);
    }

    private static void DrawPumpkin(PixelSurface surface, int cx, int cy, int rx, int ry, bool blink)
    {
        Color32 body = new Color32(146, 140, 100, 255);
        Color32 shade = new Color32(116, 110, 78, 255);
        Color32 dark = new Color32(10, 8, 16, 255);
        Color32 stalk = new Color32(70, 92, 52, 255);

        for (int y = -ry; y <= ry; y++)
        {
            float t = 1f - (float)(y * y) / (ry * ry);
            int span = Mathf.RoundToInt(rx * Mathf.Sqrt(Mathf.Max(0f, t)));
            surface.Fill(cx - span, cy + y, span * 2 + 1, 1, body);
        }

        surface.Fill(cx, cy - ry + 2, 1, ry * 2 - 3, shade);
        surface.Fill(cx - rx / 2, cy - ry + 3, 1, ry * 2 - 6, shade);
        surface.Fill(cx + rx / 2, cy - ry + 3, 1, ry * 2 - 6, shade);

        surface.Fill(cx - 1, cy + ry - 1, 3, 4, stalk);

        if (blink)
        {
            surface.Fill(cx - 6, cy + 2, 3, 1, dark);
            surface.Fill(cx + 4, cy + 2, 3, 1, dark);
        }
        else
        {
            surface.Fill(cx - 6, cy + 1, 3, 3, dark);
            surface.Fill(cx + 4, cy + 1, 3, 3, dark);
        }

        surface.Fill(cx - 4, cy - 4, 9, 2, dark);
    }

    // ------------------------------------------------------------------
    // Cara Main
    // ------------------------------------------------------------------

    private void DrawHowTo(PixelSurface surface)
    {
        PixelFont.DrawCentered(surface, "CARA MAIN", PanelWidth / 2, 176, PixelPalette.Red, 2, true);
        surface.Fill(24, 166, PanelWidth - 48, 1, DividerColor);

        string[] left =
        {
            "WASD = GERAK",
            "MOUSE = AIM",
            "KLIK = TEMBAK",
            "R = RELOAD"
        };

        string[] right =
        {
            "TAB = BUFF",
            "ESC = JEDA",
            "1 2 3 = UPGRADE",
            "AMBIL ORB"
        };

        for (int i = 0; i < left.Length; i++)
        {
            int y = 146 - i * 16;
            PixelFont.Draw(surface, left[i], 28, y, Cream, 1);

            PixelFont.Draw(surface, right[i], 196, y, Cream, 1);
        }

        PixelFont.DrawCentered(surface, "KALAHKAN BOSS FASE 5 DAN 10", PanelWidth / 2, 74, PixelPalette.Cyan, 1);
        PixelFont.DrawCentered(surface, "BELI KARAKTER DAN SENJATA DI MENU", PanelWidth / 2, 60, DimText, 1);

        DrawBottomBar(surface);
        DrawNavButton(surface, BackNavRect(), "KEMBALI", hoverBack, true);
        PixelFont.DrawCentered(surface, "ESC = KEMBALI", PanelWidth / 2, NavButtonY + 4, DimText, 1);
    }

    // ------------------------------------------------------------------
    // Character / Weapon Selection
    // ------------------------------------------------------------------

    private void DrawSelection(PixelSurface surface, bool characters)
    {
        string[] names = characters ? CharacterNames : WeaponNames;
        bool[] unlocked = characters ? characterUnlocked : weaponUnlocked;
        int[] prices = characters ? CharacterPrices : WeaponPrices;

        int selected = characters ? characterIndex : weaponIndex;
        bool isUnlocked = unlocked[selected];
        int price = prices[selected];

        PixelFont.DrawShadowed(surface, characters ? "PILIH KARAKTER" : "PILIH SENJATA",
            NavButtonMargin, 186, PixelPalette.Text, PixelPalette.TextShadow, 2);
        DrawCoinLabel(surface);

        PixelFont.DrawShadowed(surface, names[selected], NavButtonMargin, 168,
            isUnlocked ? PixelPalette.Gold : DimText, PixelPalette.TextShadow, 2);

        DrawSelectionInfo(surface, characters, selected, isUnlocked, price);

        for (int i = 0; i < names.Length; i++)
            DrawCircleCard(surface, i, i == selected, unlocked[i], characters);

        DrawBottomBar(surface);

        int coins = CoinWallet.ReadSavedCoins();
        bool purchasable = !isUnlocked && price > 0;
        bool affordable = purchasable && coins >= price;
        bool nextEnabled = isUnlocked || affordable;

        string nextLabel = isUnlocked
            ? "LANJUT"
            : purchasable ? "BELI " + price : "TERKUNCI";

        DrawNavButton(surface, BackNavRect(), "KEMBALI", hoverBack, true);
        DrawNavButton(surface, NextNavRect(), nextLabel, hoverNext, nextEnabled);

        string hint = isUnlocked
            ? "ENTER LANJUT   ESC KEMBALI"
            : purchasable ? "BELI PAKAI KOIN   ESC KEMBALI" : "SEGERA HADIR   ESC KEMBALI";

        PixelFont.DrawCentered(surface, hint, PanelWidth / 2, BarHeight + 4, DimText, 1, true);

        if (noticeTimer > 0f && !string.IsNullOrEmpty(notice))
        {
            PixelFont.DrawCentered(surface, notice, PanelWidth / 2, NoticeY,
                ErrorRed, 2, true);
        }
    }

    private static void DrawSelectionInfo(PixelSurface surface, bool characters,
        int selected, bool unlocked, int price)
    {
        string[] info = characters
            ? (CharacterInfo[selected].Length > 0 ? CharacterInfo[selected] : new[] { LockedInfo })
            : (WeaponInfo[selected].Length > 0 ? WeaponInfo[selected] : new[] { LockedInfo });

        for (int i = 0; i < info.Length; i++)
        {
            Color32 color = i == 0 ? Cream : DimText;
            PixelFont.DrawShadowed(surface, info[i], NavButtonMargin,
                InfoTopY - i * InfoPitch, color, PixelPalette.TextShadow, 1);
        }

        // Harga selalu terlihat supaya pemain tahu apa yang bisa dibeli.
        int priceY = InfoTopY - info.Length * InfoPitch - 2;

        if (price > 0)
        {
            string label = unlocked ? "SUDAH DIBUKA" : "HARGA " + price;
            PixelFont.DrawShadowed(surface, label, NavButtonMargin, priceY,
                PixelPalette.Gold, PixelPalette.TextShadow, 1);
        }
        else if (unlocked)
        {
            PixelFont.DrawShadowed(surface, "GRATIS", NavButtonMargin, priceY,
                PixelPalette.Gold, PixelPalette.TextShadow, 1);
        }
        else
        {
            PixelFont.DrawShadowed(surface, ComingSoon, NavButtonMargin, priceY,
                DimText, PixelPalette.TextShadow, 1);
        }
    }

    private void DrawCircleCard(PixelSurface surface, int index, bool selected,
        bool unlocked, bool characters)
    {
        int cx = CircleX(index);
        int cy = CircleCenterY;

        DrawDisc(surface, cx, cy, CircleRadius - 1, selected ? CardBackSelected : CardBack);
        DrawRing(surface, cx, cy, CircleRingRadius, 1, selected ? PixelPalette.Gold : DimBorder);

        if (selected)
        {
            // Ring luar berdenyut halus supaya pilihan terasa hidup.
            bool pulse = Mathf.Sin(clock * 4.2f) > 0f;
            DrawRing(surface, cx, cy, CircleRingRadius + 1, 1, pulse ? PixelPalette.Gold : PixelPalette.RedLight);
        }

        DrawCircleIcon(surface, cx, cy, characters, index, unlocked);
    }

    private void DrawCircleIcon(PixelSurface surface, int cx, int cy,
        bool characters, int variant, bool unlocked)
    {
        if (!unlocked)
        {
            DrawLock(surface, cx - 4, cy - 4);
            return;
        }

        // Ikon Jake/Valentine digambar oleh SpriteRenderer asli.
        if (characters && (jakePortrait != null || valentinePortrait != null)) return;

        if (characters)
        {
            Color32 skin = new Color32(238, 201, 164, 255);
            Color32 tunic = variant == 1 ? new Color32(150, 158, 172, 255)
                : variant == 2 ? new Color32(92, 64, 142, 255)
                : new Color32(72, 132, 84, 255);
            Color32 pants = variant == 1 ? new Color32(96, 102, 114, 255)
                : variant == 2 ? new Color32(46, 36, 62, 255)
                : new Color32(66, 50, 38, 255);
            Color32 hair = new Color32(112, 72, 46, 255);
            Color32 dark = new Color32(44, 34, 30, 255);

            surface.Fill(cx - 5, cy - 13, 4, 6, pants);
            surface.Fill(cx + 2, cy - 13, 4, 6, pants);

            surface.Fill(cx - 6, cy - 8, 13, 9, tunic);
            surface.Fill(cx - 1, cy - 6, 2, 7, skin);

            surface.Fill(cx - 4, cy + 1, 9, 7, skin);
            surface.Fill(cx - 5, cy + 6, 11, 3, hair);
            surface.Fill(cx - 5, cy + 3, 2, 4, hair);
            surface.Fill(cx + 4, cy + 3, 2, 4, hair);

            surface.Px(cx - 2, cy + 4, dark);
            surface.Px(cx + 1, cy + 4, dark);

            return;
        }

        Color32 metal = new Color32(156, 166, 178, 255);
        Color32 metalDark = new Color32(86, 92, 104, 255);
        Color32 wood = new Color32(140, 92, 50, 255);

        switch (variant)
        {
            case 1: // Shotgun: double barrel.
                surface.Fill(cx - 10, cy + 2, 21, 3, metal);
                surface.Fill(cx - 10, cy + 5, 21, 2, metal);
                surface.Fill(cx - 10, cy + 7, 21, 1, metalDark);
                surface.Fill(cx - 2, cy - 6, 6, 9, wood);
                surface.Fill(cx + 8, cy + 8, 3, 2, PixelPalette.Gold);
                break;

            case 2: // Rifle: laras panjang + scope.
                surface.Fill(cx - 11, cy + 2, 23, 3, metal);
                surface.Fill(cx - 11, cy + 5, 23, 1, metalDark);
                surface.Fill(cx - 4, cy + 6, 7, 2, metalDark);
                surface.Fill(cx - 2, cy + 8, 3, 2, PixelPalette.CyanDark);
                surface.Fill(cx - 7, cy - 5, 5, 7, wood);
                surface.Fill(cx + 9, cy + 6, 3, 2, PixelPalette.Gold);
                break;

            default: // Pistol.
                surface.Fill(cx - 9, cy + 1, 17, 4, metal);
                surface.Fill(cx - 9, cy + 4, 17, 1, metalDark);
                surface.Fill(cx - 3, cy - 6, 5, 8, wood);
                surface.Fill(cx + 1, cy - 2, 5, 2, metalDark);
                surface.Fill(cx + 6, cy + 5, 2, 2, PixelPalette.Gold);
                break;
        }
    }

    // ------------------------------------------------------------------
    // Bagian umum
    // ------------------------------------------------------------------

    private void DrawBottomBar(PixelSurface surface)
    {
        surface.Fill(0, 0, PanelWidth, BarHeight, BarColor);
        surface.Fill(0, BarHeight - 1, PanelWidth, 1, DividerColor);
    }

    /// <summary>
    /// Label koin mengikuti gaya HUD fase di game: teks emas berbayangan
    /// skala 2, dengan flash putih sesaat setelah pembelian berhasil.
    /// </summary>
    private void DrawCoinLabel(PixelSurface surface)
    {
        int coins = CoinWallet.ReadSavedCoins();
        string text = "KOIN " + coins;
        int width = PixelFont.Measure(text, 2);

        Color32 color = PixelPalette.Gold;
        int y = 186;

        if (coinFlashTimer > 0f)
        {
            float t = 1f - coinFlashTimer / CoinFlashTime;
            color = PixelPalette.White;
            y += Mathf.RoundToInt(Mathf.Sin(t * Mathf.PI) * 1.5f);
        }

        PixelFont.DrawShadowed(surface, text,
            PanelWidth - NavButtonMargin - width, y,
            color, PixelPalette.TextShadow, 2);
    }

    private static void DrawNavButton(PixelSurface surface, RectInt rect,
        string label, bool highlighted, bool enabled)
    {
        Color32 border = enabled && highlighted ? PixelPalette.BorderBright : DimBorder;
        Color32 fill = enabled && highlighted ? PixelPalette.PanelLight : CardBack;
        Color32 text = !enabled ? DimText : (highlighted ? PixelPalette.Gold : MutedRed);

        surface.Fill(rect.x, rect.y, rect.width, rect.height, border);
        surface.Fill(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2, fill);

        PixelFont.DrawCentered(surface, label, rect.x + rect.width / 2, rect.y + 6, text, 1);
    }

    private static void DrawDisc(PixelSurface surface, int cx, int cy, int radius, Color32 color)
    {
        for (int y = -radius; y <= radius; y++)
        {
            int span = Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y)));
            surface.Fill(cx - span, cy + y, span * 2 + 1, 1, color);
        }
    }

    private static void DrawRing(PixelSurface surface, int cx, int cy,
        int radius, int thickness, Color32 color)
    {
        int inner = Mathf.Max(0, radius - thickness);

        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++)
            {
                int distanceSquared = x * x + y * y;
                if (distanceSquared > radius * radius) continue;
                if (distanceSquared < inner * inner) continue;

                surface.Px(cx + x, cy + y, color);
            }
        }
    }

    /// <summary>
    /// Bulan sabit tipis untuk penanda item terpilih.
    /// direction = 1 membuka ke kanan seperti "(", -1 seperti ")".
    /// </summary>
    private static void DrawCrescent(PixelSurface surface, int cx, int cy,
        int radius, Color32 color, int direction)
    {
        int inner = Mathf.Max(1, radius - 2);
        int offset = Mathf.RoundToInt(radius * 0.55f) * (direction >= 0 ? 1 : -1);
        int innerSquared = inner * inner;
        int outerSquared = radius * radius;

        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++)
            {
                if (x * x + y * y > outerSquared) continue;

                int dx = x - offset;
                if (dx * dx + y * y < innerSquared) continue;

                surface.Px(cx + x, cy + y, color);
            }
        }
    }

    private static void DrawLock(PixelSurface surface, int x, int y)
    {
        Color32 shackle = new Color32(160, 150, 130, 255);
        Color32 body = PixelPalette.Gold;

        surface.Fill(x + 2, y + 4, 1, 3, shackle);
        surface.Fill(x + 5, y + 4, 1, 3, shackle);
        surface.Fill(x + 2, y + 7, 4, 1, shackle);
        surface.Fill(x, y, 8, 5, body);
        surface.Px(x + 3, y + 2, new Color32(50, 40, 30, 255));
        surface.Px(x + 4, y + 2, new Color32(50, 40, 30, 255));
    }

    private static Color32 WithAlpha(Color32 color, float alpha)
    {
        color.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
        return color;
    }

    /// <summary>
    /// Menaruh potret karakter (sprite asli) besar di sisi kanan, sesuai
    /// referensi. Tampil di layar karakter (kalau terbuka) dan layar senjata.
    /// Valentine memakai art rambut peraknya sendiri kalau sudah tersedia.
    /// </summary>
    private void UpdatePortrait()
    {
        bool selectionScreen = screen == MenuScreen.Character || screen == MenuScreen.Weapon;

        bool showPortrait = screen == MenuScreen.Weapon ||
            (screen == MenuScreen.Character &&
             characterIndex >= 0 && characterIndex < characterUnlocked.Length &&
             characterUnlocked[characterIndex]);

        bool showIcons = screen == MenuScreen.Character &&
            (jakePortrait != null || valentinePortrait != null);

        if (portraitRenderer != null)
        {
            Sprite portrait = PortraitSpriteFor(screen == MenuScreen.Weapon
                ? LoadoutSelection.CharacterIndex
                : characterIndex);

            if (!showPortrait || portrait == null)
            {
                portraitRenderer.enabled = false;
            }
            else
            {
                int bob = Mathf.RoundToInt(Mathf.Sin(clock * 2.2f) * 1.2f);
                PlaceSprite(portraitRenderer, portrait, sortingOrder + 1,
                    PortraitCenterX, PortraitCenterY + bob, PortraitHeight);
            }
        }

        UpdateTitleModels();

        if (characterIcons == null) return;

        for (int i = 0; i < characterIcons.Length; i++)
        {
            Sprite icon = PortraitSpriteFor(i);
            bool show = showIcons && icon != null &&
                i < characterUnlocked.Length && characterUnlocked[i];
            if (!show)
            {
                characterIcons[i].enabled = false;
                continue;
            }

            PlaceSprite(characterIcons[i], icon, sortingOrder + 2,
                CircleX(i), CircleCenterY, IconHeight);
        }

        if (!selectionScreen && portraitRenderer != null) portraitRenderer.enabled = false;
    }

    /// <summary>
    /// Duo model ilustrasi khusus di layar judul: Jake di kiri dan
    /// Valentine di kanan, mengapit judul. Hanya tampil di MenuScreen.Title.
    /// </summary>
    private bool titleSpritesTried;

    /// <summary>
    /// Fallback runtime: muat ilustrasi title dari Resources/Menu kalau
    /// referensi scene kosong (mis. scene belum termuat ulang di Editor
    /// setelah field ditambah). Tanpa ini duo title bisa diam-diam hilang.
    /// </summary>
    private void ResolveTitleSprites()
    {
        if (titleSpritesTried) return;
        titleSpritesTried = true;

        if (titleJake != null && titleValentine != null) return;

        Sprite[] menuSprites = Resources.LoadAll<Sprite>("Menu");
        for (int i = 0; i < menuSprites.Length; i++)
        {
            Sprite sprite = menuSprites[i];
            if (sprite == null) continue;

            if (titleJake == null && sprite.name.Contains("jake_title"))
                titleJake = sprite;
            else if (titleValentine == null && sprite.name.Contains("valentine_title"))
                titleValentine = sprite;
        }

        // Terakhir: pakai potret biasa supaya tetap ada model di title.
        if (titleJake == null) titleJake = jakePortrait;
        if (titleValentine == null) titleValentine = valentinePortrait;

        if (titleJake == null || titleValentine == null)
        {
            Debug.LogWarning("[MainMenuUI] Sprite title tidak ditemukan di Resources/Menu. " +
                "Pastikan jake_title.png & valentine_title.png ter-import sebagai Sprite.");
        }
    }

    private void UpdateTitleModels()
    {
        ResolveTitleSprites();

        bool show = screen == MenuScreen.Title;

        if (titleJakeRenderer != null)
        {
            if (!show || titleJake == null)
            {
                titleJakeRenderer.enabled = false;
            }
            else
            {
                int bob = Mathf.RoundToInt(Mathf.Sin(clock * 2.0f) * 1.2f);
                PlaceSprite(titleJakeRenderer, titleJake, sortingOrder + 1,
                    TitleJakeCenterX, TitleModelCenterY + bob, TitleModelHeight);
            }
        }

        if (titleValentineRenderer != null)
        {
            if (!show || titleValentine == null)
            {
                titleValentineRenderer.enabled = false;
            }
            else
            {
                int bob = Mathf.RoundToInt(Mathf.Sin(clock * 2.0f + 1.3f) * 1.2f);
                PlaceSprite(titleValentineRenderer, titleValentine, sortingOrder + 1,
                    TitleValentineCenterX, TitleModelCenterY + bob, TitleModelHeight);
            }
        }
    }

    /// <summary>
    /// Sprite potret per karakter. Valentine (indeks 1) memakai art sendiri;
    /// selain itu fallback ke potret Jake.
    /// </summary>
    private Sprite PortraitSpriteFor(int characterIdx)
    {
        if (characterIdx == WaveBreakerBootstrap.ValentineIndex &&
            valentinePortrait != null)
            return valentinePortrait;

        return jakePortrait;
    }

    /// <summary>
    /// Menaruh sprite karakter pada posisi piksel surface dengan tinggi tertentu,
    /// mengoreksi pivot sprite yang tidak di tengah.
    /// </summary>
    private void PlaceSprite(SpriteRenderer renderer, Sprite sprite, int order,
        int px, int py, int pixelHeight)
    {
        if (renderer == null || sprite == null) return;

        float spriteHeight = sprite.bounds.size.y;
        if (spriteHeight <= 0.0001f)
        {
            renderer.enabled = false;
            return;
        }

        float scale = (pixelHeight / pixelsPerUnit) / spriteHeight;
        Vector3 center = SurfaceToLocal(px, py);

        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        renderer.transform.localScale = new Vector3(scale, scale, 1f);
        renderer.transform.localPosition = center - sprite.bounds.center * scale;
        renderer.enabled = true;
    }

    // ------------------------------------------------------------------
    // Tata letak & kanvas
    // ------------------------------------------------------------------

    private static RectInt TitleRowRect(int index)
    {
        int y = MenuFirstY - index * MenuPitch;
        int width = PixelFont.Measure(TitleLabels[index], 2) + 44;
        return new RectInt(PanelWidth / 2 - width / 2, y - 3, width, 16);
    }

    private static int CircleX(int index)
    {
        return CircleFirstX + index * CirclePitch;
    }

    private static RectInt CircleHitRect(int index)
    {
        return new RectInt(
            CircleX(index) - CircleRingRadius,
            CircleCenterY - CircleRingRadius,
            CircleRingRadius * 2 + 1,
            CircleRingRadius * 2 + 1);
    }

    private static RectInt BackNavRect()
    {
        return new RectInt(NavButtonMargin, NavButtonY, NavButtonWidth, NavButtonHeight);
    }

    private static RectInt NextNavRect()
    {
        int x = PanelWidth - NavButtonMargin - NavButtonWidth;
        return new RectInt(x, NavButtonY, NavButtonWidth, NavButtonHeight);
    }

    private static int Wrap(int value, int count)
    {
        int wrapped = value % count;
        return wrapped < 0 ? wrapped + count : wrapped;
    }

    private void ApplySurface(PixelSurface surface)
    {
        if (panelRenderer == null) return;

        if (panelTexture == null)
        {
            panelTexture = surface.ToTexture("MainMenuTexture");
            panelSprite = PixelSurface.ToSprite(panelTexture, pixelsPerUnit, "MainMenuSprite");
            panelRenderer.sprite = panelSprite;
            return;
        }

        panelTexture.SetPixels32(surface.Pixels);
        panelTexture.Apply(false, false);
    }
}
