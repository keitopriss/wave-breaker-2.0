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

    [Tooltip("Sprite Scarlett (scarlett_idle_down_0) dari Resources/Scarlett. " +
             "Kalau kosong, menu memuatnya otomatis dari Resources saat Play.")]
    [SerializeField] private Sprite scarlettPortrait;

    private const int PanelWidth = 360;
    private const int PanelHeight = 200;

    // Judul
    private const int TitleTopY = 146;
    private const int TitleBottomY = 110;
    private const int SubtitleY = 96;
    private const int MenuFirstY = 68;
    private const int MenuPitch = 24;

    // Layar selection
    private const int InfoTopY = 148;
    private const int InfoPitch = 10;
    private const int CircleCenterY = 74;
    private const int CircleRadius = 10;
    private const int CircleRingRadius = 11;
    private const int CircleFirstX = 38;
    private const int CirclePitch = 44;
    private const int NoticeY = 44;

    private const int PortraitCenterX = 276;
    private const int PortraitCenterY = 104;
    private const int PortraitHeight = 96;
    private const int IconHeight = 13;

    // Preview besar senjata terpilih di layar Pilih Senjata (sebelah kiri
    // potret karakter). 84x60 px = tiap piksel sprite senjata jadi 3x3 px.
    private const int WeaponPreviewCenterX = 190;
    private const int WeaponPreviewCenterY = 112;
    private const float WeaponPreviewWidth = 84f;
    private const float WeaponPreviewHeight = 60f;
    private const float WeaponIconMaxWidth = 18f;
    private const float WeaponIconMaxHeight = 14f;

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
    private static readonly string[] CharacterNames = { "JAKE", "VALENTINE", "SCARLETT" };
    private static readonly string[] WeaponNames = { "PISTOL", "SHOTGUN", "RIFLE" };

    /// <summary>Harga koin. 0 = gratis/bawaan, -1 = belum tersedia.</summary>
    private static readonly int[] CharacterPrices = { 0, 2000, 2500 };
    private static readonly int[] WeaponPrices = { 0, 1000, 1500 };

    private static readonly string[][] CharacterInfo =
    {
        new[] { "TANPA SKILL" },
        new[] { "ARWAH PENYERANG" },
        new[] { "GELOMBANG API TIAP TEMBAKAN KE-3", "BAKAR 3 DAMAGE PER DETIK SELAMA 3 DETIK" }
    };

    // 4 baris stats seragam untuk semua senjata (tanpa baris trait), angka
    // mengikuti WeaponController.ApplyLoadout() dan urutan/labelnya sama.
    private static readonly string[][] WeaponInfo =
    {
        new[] { "DAMAGE 1 PER PELURU", "TEMBAK 4.5 PER DETIK", "MAX AMMO 6", "RELOAD 1.5 DETIK" },
        new[] { "DAMAGE 1 PER PELURU", "TEMBAK 1.3 PER DETIK", "MAX AMMO 4", "RELOAD 2 DETIK" },
        new[] { "DAMAGE 1 PER PELURU", "TEMBAK 10 PER DETIK", "MAX AMMO 15", "RELOAD 1.7 DETIK" }
    };

    private const string LockedInfo = "BELUM TERBUKA";
    private const string ComingSoon = "SEGERA HADIR";

    // Halaman Cara Main. Baris diawali '#'= subjudul; baris berisi " = "
    // digambar dengan bagian kiri emas dan sisanya krem.
    private static readonly string[] HowToTitles =
    {
        "KONTROL",
        "MEKANIK RUN",
        "PLAYER",
        "MUSUH DAN BOSS"
    };

    private static readonly string[][] HowToPages =
    {
        new[]
        {
            "WASD = GERAK 8 ARAH",
            "MOUSE = BIDIK AIM",
            "TAHAN KLIK = TEMBAK TERUS",
            "SHIFT KIRI = DASH CEPAT",
            "RELOAD = OTOMATIS SAAT KOSONG",
            "TAB = MENU BUFF / GAME JEDA",
            "1 2 3 = PILIH UPGRADE",
            "ESC = JEDA GAME"
        },
        new[]
        {
            "#TUJUAN RUN",
            "BERTAHAN SAMPAI FASE 10 SELESAI",
            "NAIK FASE BERDASARKAN WAKTU",
            "FASE 1 = 60 DETIK",
            "FASE BERIKUTNYA = 120 DETIK",
            "#PROGRES",
            "BUNUH MUSUH = ORB XP DAN KOIN JATUH",
            "AMBIL ORB UNTUK NAIK LEVEL",
            "NAIK LEVEL = PILIH 1 DARI 3 UPGRADE",
            "KOIN DAN UNLOCK TERSIMPAN PERMANEN"
        },
        new[]
        {
            "#KARAKTER DAN SENJATA",
            "JAKE GRATIS = TANPA SKILL",
            "VALENTINE 2000 = ARWAH PENYERANG",
            "SETIAP KILL KAMU MEMUNCULKAN ARWAH",
            "MAKS 6 ARWAH / BOSS KEBAL ARWAH",
            "SCARLETT 2500 = GELOMBANG API",
            "TIAP TEMBAKAN KE-3 / BAKAR 3 DAMAGE PER DETIK",
            "PISTOL GRATIS = MAX AMMO 6",
            "SHOTGUN 1000 = MAX AMMO 4 / 6 PELURU SEBAR",
            "RIFLE 1500 = MAX AMMO 15 / TEMBAK CEPAT",
            "HP DI HUD KIRI ATAS",
            "HIT MASUK = KEBAL 0.6 DETIK"
        },
        new[]
        {
            "#MUSUH",
            "SPIDER FASE 1+ = KEJAR DAN CAKAR",
            "HEX CASTER FASE 2+ = JAGA JARAK / TEMBAK 3 ARAH",
            "LEMGO FASE 3+ = TANK SERUDUKAN DAN HENTAK",
            "GHOST FASE 4+ = HILANG LALU MENEBAS",
            "#BOSS",
            "MINI BOSS PADA FASE 5",
            "BOSS FASE 10 = TARGET UNTUK MENANG",
            "TIMER FASE BERHENTI SELAMA BOSS HIDUP",
            "MUSUH MAKIN BANYAK TIAP FASE"
        }
    };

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

    private SpriteRenderer[] characterIcons;
    private SpriteRenderer[] weaponIcons;
    private SpriteRenderer weaponPreviewRenderer;
    private PixelSurface surface;

    // Potret Scarlett cadangan dari Resources kalau field scene belum diisi.
    private Sprite scarlettFallback;
    private bool scarlettFallbackTried;

    // Sprite senjata asli (side) dari Resources/Weapon, sama dengan yang
    // dipegang player saat run.
    private Sprite[] weaponSprites;
    private bool weaponSpritesTried;

    private MenuScreen screen = MenuScreen.Title;
    private bool[] characterUnlocked;
    private bool[] weaponUnlocked;

    private int titleIndex;
    private int characterIndex;
    private int weaponIndex;

    private bool hoverBack;
    private bool hoverNext;
    private bool hoverHowToPrev;
    private bool hoverHowToNext;

    private int howToPage;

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

        // Ikon mini tiap karakter di lingkaran pilihan.
        characterIcons = new SpriteRenderer[CharacterNames.Length];
        for (int i = 0; i < characterIcons.Length; i++)
        {
            characterIcons[i] = CreateRenderer("CharacterIcon" + i, sortingOrder + 2, content.transform);
            characterIcons[i].enabled = false;
        }

        // Ikon mini tiap senjata di lingkaran pilihan (sprite senjata asli).
        weaponIcons = new SpriteRenderer[WeaponNames.Length];
        for (int i = 0; i < weaponIcons.Length; i++)
        {
            weaponIcons[i] = CreateRenderer("WeaponIcon" + i, sortingOrder + 2, content.transform);
            weaponIcons[i].enabled = false;
        }

        // Preview besar senjata terpilih, memakai sprite yang sama dengan
        // senjata di tangan player.
        weaponPreviewRenderer = CreateRenderer("WeaponPreview", sortingOrder + 1, content.transform);
        weaponPreviewRenderer.enabled = false;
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
            hoverHowToPrev = false;
            hoverHowToNext = false;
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
                if (left || up)
                {
                    ChangeHowToPage(-1);
                    return true;
                }

                if (right || down)
                {
                    ChangeHowToPage(1);
                    return true;
                }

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
                hoverHowToPrev = HowToPrevRect().Contains(point);
                hoverHowToNext = HowToNextRect().Contains(point);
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
                else if (HowToPrevRect().Contains(point)) ChangeHowToPage(-1);
                else if (HowToNextRect().Contains(point)) ChangeHowToPage(1);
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
                howToPage = 0;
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
        if (weaponPreviewRenderer != null) SetRendererAlpha(weaponPreviewRenderer, alpha);

        if (characterIcons != null)
        {
            for (int i = 0; i < characterIcons.Length; i++)
                SetRendererAlpha(characterIcons[i], alpha);
        }

        if (weaponIcons != null)
        {
            for (int i = 0; i < weaponIcons.Length; i++)
                SetRendererAlpha(weaponIcons[i], alpha);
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

        // Glitch kecil sesekali supaya judul terasa hidup.
        int glitch = Mathf.Repeat(clock, 6.5f) < 0.09f ? 1 : 0;

        DrawGradientTitle(surface, "WAVE", TitleTopY + bob, glitch);
        DrawGradientTitle(surface, "BREAKER", TitleBottomY + bob, -glitch);

        PixelFont.DrawCentered(surface, "SURVIVAL ARENA", PanelWidth / 2, SubtitleY, DimText, 1, true);

        // Garis pemisah pendek di kiri-kanan subtitle.
        int subtitleWidth = PixelFont.Measure("SURVIVAL ARENA", 1);
        int lineY = SubtitleY + 2;
        int lineGap = 6;
        surface.Fill(PanelWidth / 2 - subtitleWidth / 2 - lineGap - 22, lineY, 22, 1, DividerColor);
        surface.Fill(PanelWidth / 2 + subtitleWidth / 2 + lineGap, lineY, 22, 1, DividerColor);

        for (int i = 0; i < TitleLabels.Length; i++)
            DrawTitleRow(surface, i);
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
            // Panel gelap berbingkai emas seperti baris terpilih di menu jeda.
            int panelWidth = width + 52;
            int panelX = PanelWidth / 2 - panelWidth / 2;
            int panelY = y - 5;

            surface.Fill(panelX, panelY, panelWidth, 16,
                WithAlpha(PixelPalette.PanelLight, reveal));
            surface.Frame(panelX, panelY, panelWidth, 16,
                WithAlpha(PixelPalette.BorderBright, reveal));

            // Dua bulan sabit di dalam panel.
            DrawCrescent(surface, panelX + 8, y + 4, 6, WithAlpha(PixelPalette.Gold, reveal), 1);
            DrawCrescent(surface, panelX + panelWidth - 9, y + 4, 6, WithAlpha(PixelPalette.Gold, reveal), -1);
        }

        PixelFont.DrawShadowed(surface, label, leftX, y,
            WithAlpha(selected ? PixelPalette.Gold : MutedRed, reveal), PixelPalette.TextShadow, 2);
    }

    /// <summary>
    /// Judul bergradasi merah-oranye dengan outline gelap dan kilau di tepi
    /// atas. Glitch menggeser huruf sedikit saat aktif.
    /// </summary>
    private void DrawGradientTitle(PixelSurface surface, string text, int y, int glitch)
    {
        const int scale = 5;
        int width = PixelFont.Measure(text, scale);
        int height = PixelFont.MeasureHeight(scale);

        var layer = new PixelSurface(width, height);
        layer.Clear(PixelPalette.Clear);
        PixelFont.Draw(layer, text, 0, 0, PixelPalette.White, scale);

        int leftX = PanelWidth / 2 - width / 2 + glitch;

        var outline = new Color32(24, 8, 12, 255);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                BlitTitle(surface, layer, leftX + dx, y + dy, outline, false);
            }
        }

        BlitTitle(surface, layer, leftX, y, default, true);
    }

    private static void BlitTitle(PixelSurface surface, PixelSurface layer,
        int ox, int oy, Color32 flat, bool gradient)
    {
        Color32 bottom = new Color32(146, 22, 28, 255);
        Color32 top = new Color32(232, 96, 56, 255);
        Color32 shine = new Color32(255, 172, 112, 255);

        for (int ly = 0; ly < layer.Height; ly++)
        {
            float t = layer.Height <= 1 ? 0f : ly / (float)(layer.Height - 1);
            Color32 color = flat;

            if (gradient)
            {
                color = t > 0.5f
                    ? LerpColor(top, shine, (t - 0.5f) * 2f * 0.55f)
                    : LerpColor(bottom, top, t * 2f);
            }

            for (int lx = 0; lx < layer.Width; lx++)
            {
                if (layer.Pixels[ly * layer.Width + lx].a == 0) continue;
                surface.Px(ox + lx, oy + ly, color);
            }
        }
    }

    private static Color32 LerpColor(Color32 a, Color32 b, float t)
    {
        t = Mathf.Clamp01(t);
        return new Color32(
            (byte)Mathf.RoundToInt(Mathf.Lerp(a.r, b.r, t)),
            (byte)Mathf.RoundToInt(Mathf.Lerp(a.g, b.g, t)),
            (byte)Mathf.RoundToInt(Mathf.Lerp(a.b, b.b, t)),
            (byte)Mathf.RoundToInt(Mathf.Lerp(a.a, b.a, t)));
    }

    /// <summary>
    /// Latar title screen: bulan darah di belakang judul, kabut dan abu
    /// melayang, pinus di sudut, labu berkedip, dan vignette gelap di tepi.
    /// </summary>
    private void DrawTitleDecor(PixelSurface surface)
    {
        DrawBloodMoon(surface);
        DrawFog(surface);
        DrawEmbers(surface);

        DrawPine(surface, 12, 24, 38);
        DrawPine(surface, 348, 24, 38);

        // Labu berkedip sekali-sekali supaya scene tidak terasa mati.
        bool blink = Mathf.Repeat(clock + 1.3f, 5.4f) < 0.12f;

        DrawPumpkin(surface, 104, 10, 10, 8, blink);
        DrawPumpkin(surface, 256, 10, 10, 8, blink);

        DrawVignette(surface);
    }

    /// <summary>Bulan darah: lingkaran merah bertingkat yang berdenyut pelan.</summary>
    private void DrawBloodMoon(PixelSurface surface)
    {
        int cx = PanelWidth / 2;
        int cy = 132;
        int pulse = Mathf.RoundToInt(Mathf.Sin(clock * 0.9f) * 1.5f);
        int radius = 46 + pulse;

        // Glow luar tipis.
        DrawDisc(surface, cx, cy, radius + 5, new Color32(70, 14, 18, 60));
        DrawDisc(surface, cx, cy, radius + 2, new Color32(96, 20, 24, 90));

        // Bulan gelap dengan tepi menyala.
        DrawDisc(surface, cx, cy, radius, new Color32(52, 14, 20, 255));
        DrawRing(surface, cx, cy, radius, 2, new Color32(150, 34, 40, 255));
        DrawRing(surface, cx, cy, radius + 1, 1, new Color32(200, 56, 60, 200));

        // Kawah samar.
        DrawDisc(surface, cx - 16, cy + 10, 7, new Color32(44, 11, 16, 255));
        DrawDisc(surface, cx + 14, cy - 12, 5, new Color32(44, 11, 16, 255));
        DrawDisc(surface, cx + 4, cy + 22, 4, new Color32(44, 11, 16, 255));
    }

    /// <summary>Kabut horizontal tipis di bagian bawah layar.</summary>
    private void DrawFog(PixelSurface surface)
    {
        for (int band = 0; band < 4; band++)
        {
            int y = 6 + band * 7;
            float drift = Mathf.Sin(clock * 0.35f + band * 1.7f) * 6f;
            int offset = Mathf.RoundToInt(drift);
            byte alpha = (byte)(26 - band * 4);

            surface.Fill(offset, y, PanelWidth, 3, new Color32(150, 140, 170, alpha));
        }
    }

    /// <summary>Partikel abu merah yang melayang naik perlahan.</summary>
    private void DrawEmbers(PixelSurface surface)
    {
        const int count = 16;

        for (int i = 0; i < count; i++)
        {
            float speed = 5f + (i % 5) * 2.5f;
            float y = Mathf.Repeat(16f + i * 11f + clock * speed, 170f);
            float x = 18f + Mathf.Repeat(i * 47f + Mathf.Sin(clock * 0.6f + i) * 9f, 324f);

            float fade = Mathf.Clamp01(1f - y / 170f);
            byte alpha = (byte)Mathf.RoundToInt(50 + 120 * fade);

            surface.Px((int)x, (int)y, new Color32(224, 96, 64, alpha));

            if (i % 4 == 0 && fade > 0.5f)
                surface.Px((int)x + 1, (int)y, new Color32(180, 60, 48, (byte)(alpha / 2)));
        }
    }

    /// <summary>Vignette: tepi layar dibuat makin gelap.</summary>
    private void DrawVignette(PixelSurface surface)
    {
        var shade = new Color32(8, 6, 12, 255);

        for (int i = 0; i < 8; i++)
        {
            byte alpha = (byte)(8 + i * 6);
            var color = new Color32(shade.r, shade.g, shade.b, alpha);

            surface.Fill(0, i, PanelWidth, 1, color);
            surface.Fill(0, PanelHeight - 1 - i, PanelWidth, 1, color);
            surface.Fill(i, 0, 1, PanelHeight, color);
            surface.Fill(PanelWidth - 1 - i, 0, 1, PanelHeight, color);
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

    private const int HowToPanelX = 16;
    private const int HowToPanelY = 34;
    private const int HowToPanelW = PanelWidth - 32;
    private const int HowToPanelH = 131;
    private const int HowToTextLeftX = HowToPanelX + 10;
    private const int HowToTextTopY = 153;
    private const int HowToTextBottomY = 41;
    private const int HowToMinPitch = 9;
    private const int HowToMaxPitch = 13;
    private const int HowToHeadingExtra = 4;
    private const int HowToChipPadX = 3;
    private const int HowToChipPadY = 2;

    private void DrawHowTo(PixelSurface surface)
    {
        // Latar berkabut + vignette, konsisten dengan layar selection.
        DrawFog(surface);
        DrawVignette(surface);

        int page = Mathf.Clamp(howToPage, 0, HowToTitles.Length - 1);
        howToPage = page;

        PixelFont.DrawCentered(surface, HowToTitles[page], PanelWidth / 2, 178,
            PixelPalette.Red, 2, true);
        DrawHowToDivider(surface);
        DrawHowToPanel(surface);

        string[] lines = HowToPages[page];
        float elapsed = clock - screenShownAt;

        // Layout dua kolom: semua chip kunci di halaman ini disamakan lebarnya
        // dengan kunci terpanjang, jadi kolom deskripsi selalu lurus.
        int keyColumnWidth = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            int separator = lines[i].IndexOf(" = ", System.StringComparison.Ordinal);
            if (separator <= 0) continue;
            int width = PixelFont.Measure(lines[i].Substring(0, separator), 1) + HowToChipPadX * 2;
            if (width > keyColumnWidth) keyColumnWidth = width;
        }

        // Pitch adaptif per halaman: halaman berisi sedikit baris dapat jarak
        // lebih renggang; halaman padat mengecil supaya tetap di dalam panel.
        int headingCount = 0;
        for (int i = 1; i < lines.Length; i++)
            if (lines[i].StartsWith("#")) headingCount++;

        int span = HowToTextTopY - HowToTextBottomY;
        int gaps = Mathf.Max(1, lines.Length - 1);
        int extraTotal = headingCount * HowToHeadingExtra;
        int pitch = Mathf.Clamp(
            Mathf.FloorToInt((span - extraTotal) / (float)gaps),
            HowToMinPitch, HowToMaxPitch);
        int blockSpan = (lines.Length - 1) * pitch + extraTotal;
        int offset = Mathf.Max(0, (span - blockSpan) / 2);
        int cursorY = HowToTextTopY - offset;

        for (int i = 0; i < lines.Length; i++)
        {
            bool heading = lines[i].StartsWith("#");
            if (i > 0)
            {
                cursorY -= pitch;
                if (heading) cursorY -= HowToHeadingExtra;
            }

            // Baris muncul bergantian seperti baris menu title.
            float reveal = Mathf.Clamp01((elapsed - i * 0.04f) / 0.15f);
            if (reveal <= 0f) continue;

            int y = cursorY - Mathf.RoundToInt((1f - reveal) * 5f);
            DrawHowToLine(surface, lines[i], HowToTextLeftX, y, reveal, keyColumnWidth);
        }

        DrawBottomBar(surface);
        DrawNavButton(surface, BackNavRect(), "KEMBALI", hoverBack, true);
        DrawHowToPageButton(surface, HowToPrevRect(), false, hoverHowToPrev);
        DrawHowToPageButton(surface, HowToNextRect(), true, hoverHowToNext);

        PixelFont.DrawCentered(surface,
            "HAL " + (page + 1) + "/" + HowToTitles.Length,
            PanelWidth / 2, NavButtonY + 6, DimText, 1);

        string hint = "ESC = KEMBALI";
        int hintWidth = PixelFont.Measure(hint, 1);
        PixelFont.Draw(surface, hint, PanelWidth - NavButtonMargin - hintWidth,
            NavButtonY + 6, DimText, 1);
    }

    /// <summary>Garis pembatas judul dengan ornamen belah ketupat emas di tengah.</summary>
    private static void DrawHowToDivider(PixelSurface surface)
    {
        int cx = PanelWidth / 2;
        int y = 168;
        int leftX = 24;
        int rightEnd = PanelWidth - 24;
        int gap = 8;

        surface.Fill(leftX, y, cx - gap - leftX, 1, DividerColor);
        surface.Fill(cx + gap, y, rightEnd - (cx + gap), 1, DividerColor);

        Color32 gold = PixelPalette.Gold;
        surface.Fill(cx, y - 2, 1, 1, gold);
        surface.Fill(cx - 1, y - 1, 3, 1, gold);
        surface.Fill(cx - 2, y, 5, 1, gold);
        surface.Fill(cx - 1, y + 1, 3, 1, gold);
        surface.Fill(cx, y + 2, 1, 1, gold);
    }

    /// <summary>Panel konten Cara Main: kotak gelap berborder dengan aksen sudut emas.</summary>
    private static void DrawHowToPanel(PixelSurface surface)
    {
        int x = HowToPanelX;
        int y = HowToPanelY;
        int w = HowToPanelW;
        int h = HowToPanelH;

        surface.Fill(x, y, w, h, new Color32(24, 19, 17, 215));

        Color32 border = new Color32(104, 82, 54, 255);
        surface.Fill(x, y, w, 1, border);
        surface.Fill(x, y + h - 1, w, 1, border);
        surface.Fill(x, y, 1, h, border);
        surface.Fill(x + w - 1, y, 1, h, border);

        Color32 accent = PixelPalette.Border;
        surface.Fill(x, y, 4, 1, accent);
        surface.Fill(x, y, 1, 4, accent);
        surface.Fill(x + w - 4, y, 4, 1, accent);
        surface.Fill(x + w - 1, y, 1, 4, accent);
        surface.Fill(x, y + h - 1, 4, 1, accent);
        surface.Fill(x, y + h - 4, 1, 4, accent);
        surface.Fill(x + w - 4, y + h - 1, 4, 1, accent);
        surface.Fill(x + w - 1, y + h - 4, 1, 4, accent);
    }

    /// <summary>
    /// Satu baris Cara Main: awalan '#' = subjudul emas dengan penanda kecil;
    /// "KUNCI = isi" digambar sebagai chip tombol emas + tanda '=' + deskripsi
    /// krem (posisi '=' dan deskripsi sejajar satu kolom per halaman); sisanya
    /// krem biasa.
    /// </summary>
    private static void DrawHowToLine(PixelSurface surface, string line,
        int x, int y, float alpha, int keyColumnWidth)
    {
        if (line.StartsWith("#"))
        {
            surface.Fill(x, y, 2, 5, WithAlpha(PixelPalette.Gold, alpha));
            PixelFont.Draw(surface, line.Substring(1), x + 6, y,
                WithAlpha(PixelPalette.Gold, alpha), 1);
            return;
        }

        int separator = line.IndexOf(" = ", System.StringComparison.Ordinal);
        if (separator > 0)
        {
            string key = line.Substring(0, separator);
            string desc = line.Substring(separator + 3);

            int chipWidth = keyColumnWidth > 0
                ? keyColumnWidth
                : PixelFont.Measure(key, 1) + HowToChipPadX * 2;
            int chipX = x;
            int chipY = y - HowToChipPadY;
            int chipH = PixelFont.GlyphHeight + HowToChipPadY * 2;

            // Chip tombol: kotak mini berborder dengan teks kunci emas.
            surface.Fill(chipX, chipY, chipWidth, chipH,
                WithAlpha(PixelPalette.PanelLight, alpha));
            Color32 chipBorder = WithAlpha(new Color32(140, 112, 72, 255), alpha);
            surface.Fill(chipX, chipY, chipWidth, 1, chipBorder);
            surface.Fill(chipX, chipY + chipH - 1, chipWidth, 1, chipBorder);
            surface.Fill(chipX, chipY, 1, chipH, chipBorder);
            surface.Fill(chipX + chipWidth - 1, chipY, 1, chipH, chipBorder);
            PixelFont.Draw(surface, key, chipX + HowToChipPadX, y,
                WithAlpha(PixelPalette.Gold, alpha), 1);

            int eqX = chipX + chipWidth + 4;
            PixelFont.Draw(surface, "=", eqX, y, WithAlpha(DimText, alpha), 1);

            int descX = eqX + PixelFont.Measure("=", 1) + 5;
            PixelFont.Draw(surface, desc, descX, y, WithAlpha(Cream, alpha), 1);
            return;
        }

        PixelFont.Draw(surface, line, x, y, WithAlpha(Cream, alpha), 1);
    }

    /// <summary>Tombol kecil bergambar chevron untuk ganti halaman Cara Main.</summary>
    private static void DrawHowToPageButton(PixelSurface surface, RectInt rect,
        bool next, bool highlighted)
    {
        Color32 border = highlighted ? PixelPalette.BorderBright : DimBorder;
        Color32 fill = highlighted ? PixelPalette.PanelLight : CardBack;

        surface.Fill(rect.x, rect.y, rect.width, rect.height, border);
        surface.Fill(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2, fill);

        Color32 color = highlighted ? PixelPalette.Gold : DimText;
        int cx = rect.x + rect.width / 2;
        int cy = rect.y + rect.height / 2;

        // Chevron 3x5 piksel (diskalakan 2x), digambar manual karena
        // PixelFont tidak punya glyph panah.
        for (int row = -2; row <= 2; row++)
        {
            int px = (2 - Mathf.Abs(row)) - 1;
            if (!next) px = -px;

            surface.Fill(cx + px * 2 - 1, cy + row * 2 - 1, 2, 2, color);
        }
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

        // Latar berkabut + vignette, konsisten dengan title screen.
        DrawFog(surface);
        DrawVignette(surface);

        PixelFont.DrawShadowed(surface, characters ? "PILIH KARAKTER" : "PILIH SENJATA",
            NavButtonMargin, 186, PixelPalette.Text, PixelPalette.TextShadow, 2);
        surface.Fill(NavButtonMargin, 181, PanelWidth - NavButtonMargin * 2, 1, DividerColor);
        DrawCoinLabel(surface);

        // Nama dengan bayangan berlapis supaya lebih menonjol.
        PixelFont.DrawShadowed(surface, names[selected], NavButtonMargin + 1, 167,
            new Color32(90, 18, 20, 255), PixelPalette.TextShadow, 2);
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

        // Badge harga dengan ikon koin, selalu terlihat supaya pemain tahu
        // apa yang bisa dibeli.
        int badgeY = InfoTopY - info.Length * InfoPitch - 5;

        if (price > 0 && !unlocked)
        {
            DrawPriceBadge(surface, "HARGA " + price, badgeY, PixelPalette.Gold);
        }
        else if (unlocked)
        {
            DrawPriceBadge(surface, price > 0 ? "TERBUKA" : "GRATIS", badgeY, PixelPalette.Gold);
        }
        else
        {
            DrawPriceBadge(surface, ComingSoon, badgeY, DimText);
        }
    }

    /// <summary>Badge kecil berisi ikon koin + label harga/status.</summary>
    private static void DrawPriceBadge(PixelSurface surface, string label, int y, Color32 color)
    {
        int textWidth = PixelFont.Measure(label, 1);
        int width = textWidth + 14;
        int x = NavButtonMargin;

        surface.Fill(x, y - 2, width, 9, new Color32(22, 18, 16, 200));
        surface.Frame(x, y - 2, width, 9, new Color32(90, 72, 50, 220));

        DrawCoinIcon(surface, x + 4, y + 2);
        PixelFont.DrawShadowed(surface, label, x + 9, y,
            color, PixelPalette.TextShadow, 1);
    }

    /// <summary>Ikon koin emas kecil (5x5).</summary>
    private static void DrawCoinIcon(PixelSurface surface, int cx, int cy)
    {
        DrawDisc(surface, cx, cy, 2, PixelPalette.Gold);
        surface.Px(cx, cy, new Color32(180, 130, 40, 255));
    }

    private void DrawCircleCard(PixelSurface surface, int index, bool selected,
        bool unlocked, bool characters)
    {
        int cx = CircleX(index);
        int cy = CircleCenterY;

        if (selected)
        {
            // Glow lembut di belakang lingkaran terpilih.
            DrawDisc(surface, cx, cy, CircleRingRadius + 3, new Color32(120, 80, 30, 70));
            DrawDisc(surface, cx, cy, CircleRingRadius + 2, new Color32(160, 110, 40, 60));
        }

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

        // Ikon Jake/Valentine/Scarlett digambar oleh SpriteRenderer asli.
        if (characters && (jakePortrait != null || valentinePortrait != null || ResolveScarlettPortrait() != null)) return;

        // Ikon senjata memakai sprite senjata asli (sama dengan di tangan
        // player), digambar oleh SpriteRenderer di UpdatePortrait.
        if (!characters && WeaponSpriteFor(variant) != null) return;

        // Skala ikon mengikuti radius lingkaran supaya tidak terpotong
        // setelah ukuran menu dikompakkan.
        float scale = Mathf.Clamp((CircleRadius - 1) / 11f, 0.5f, 1f);

        void Block(int x, int y, int w, int h, Color32 color)
        {
            int sx = cx + Mathf.RoundToInt(x * scale);
            int sy = cy + Mathf.RoundToInt(y * scale);
            int sw = Mathf.Max(1, Mathf.RoundToInt(w * scale));
            int sh = Mathf.Max(1, Mathf.RoundToInt(h * scale));
            surface.Fill(sx, sy, sw, sh, color);
        }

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

            Block(-5, -13, 4, 6, pants);
            Block(2, -13, 4, 6, pants);

            Block(-6, -8, 13, 9, tunic);
            Block(-1, -6, 2, 7, skin);

            Block(-4, 1, 9, 7, skin);
            Block(-5, 6, 11, 3, hair);
            Block(-5, 3, 2, 4, hair);
            Block(4, 3, 2, 4, hair);

            Block(-2, 4, 1, 1, dark);
            Block(1, 4, 1, 1, dark);

            return;
        }

        // Warna lebih terang supaya bentuk senjata tetap terbaca walau
        // lingkaran tidak dipilih.
        Color32 metal = new Color32(190, 200, 214, 255);
        Color32 metalDark = new Color32(110, 118, 132, 255);
        Color32 wood = new Color32(168, 112, 60, 255);
        Color32 woodDark = new Color32(120, 76, 38, 255);

        switch (variant)
        {
            case 1: // Shotgun: double barrel.
                Block(-7, 2, 16, 3, metal);
                Block(-7, 5, 16, 2, metal);
                Block(-7, 7, 16, 1, metalDark);
                Block(-2, -5, 5, 8, wood);
                Block(-2, -5, 2, 8, woodDark);
                Block(7, 8, 2, 2, PixelPalette.Gold);
                break;

            case 2: // Rifle: laras panjang + scope.
                Block(-8, 2, 18, 3, metal);
                Block(-8, 5, 18, 1, metalDark);
                Block(-3, 6, 6, 2, metalDark);
                Block(-2, 8, 3, 1, PixelPalette.Cyan);
                Block(-6, -4, 4, 6, wood);
                Block(-6, -4, 1, 6, woodDark);
                Block(8, 6, 2, 2, PixelPalette.Gold);
                break;

            default: // Pistol.
                Block(-6, 1, 13, 4, metal);
                Block(-6, 4, 13, 1, metalDark);
                Block(-2, -5, 4, 7, wood);
                Block(-2, -5, 1, 7, woodDark);
                Block(1, -2, 4, 2, metalDark);
                Block(5, 5, 2, 2, PixelPalette.Gold);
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

        int textX = PanelWidth - NavButtonMargin - width;
        DrawCoinIcon(surface, textX - 7, y + 4);

        PixelFont.DrawShadowed(surface, text, textX, y,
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

        bool showCharacterIcons = screen == MenuScreen.Character &&
            (jakePortrait != null || valentinePortrait != null || ResolveScarlettPortrait() != null);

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

        if (characterIcons != null)
        {
            for (int i = 0; i < characterIcons.Length; i++)
            {
                Sprite icon = PortraitSpriteFor(i);
                bool show = showCharacterIcons && icon != null &&
                    i < characterUnlocked.Length && characterUnlocked[i];
                if (!show)
                {
                    characterIcons[i].enabled = false;
                    continue;
                }

                PlaceSprite(characterIcons[i], icon, sortingOrder + 2,
                    CircleX(i), CircleCenterY, IconHeight);
            }
        }

        // Ikon senjata di lingkaran pilihan memakai sprite senjata asli,
        // sama dengan yang dipegang player saat run.
        if (weaponIcons != null)
        {
            for (int i = 0; i < weaponIcons.Length; i++)
            {
                Sprite icon = WeaponSpriteFor(i);
                bool show = screen == MenuScreen.Weapon && icon != null &&
                    i < weaponUnlocked.Length && weaponUnlocked[i];
                if (!show)
                {
                    weaponIcons[i].enabled = false;
                    continue;
                }

                PlaceSpriteFitted(weaponIcons[i], icon, sortingOrder + 2,
                    CircleX(i), CircleCenterY, WeaponIconMaxWidth, WeaponIconMaxHeight);
            }
        }

        // Preview besar senjata terpilih di layar Pilih Senjata (tetap
        // tampil walau senjata masih terkunci, supaya bentuknya bisa dilihat
        // sebelum dibeli).
        if (weaponPreviewRenderer != null)
        {
            Sprite weapon = screen == MenuScreen.Weapon ? WeaponSpriteFor(weaponIndex) : null;
            if (weapon == null)
            {
                weaponPreviewRenderer.enabled = false;
            }
            else
            {
                int bob = Mathf.RoundToInt(Mathf.Sin(clock * 2.2f + 1.1f) * 1.2f);
                PlaceSpriteFitted(weaponPreviewRenderer, weapon, sortingOrder + 1,
                    WeaponPreviewCenterX, WeaponPreviewCenterY + bob,
                    WeaponPreviewWidth, WeaponPreviewHeight);
            }
        }

        if (!selectionScreen && portraitRenderer != null) portraitRenderer.enabled = false;
    }

    /// <summary>
    /// Sprite potret per karakter. Valentine (indeks 1) dan Scarlett (indeks 2)
    /// memakai art masing-masing; selain itu fallback ke potret Jake.
    /// </summary>
    private Sprite PortraitSpriteFor(int characterIdx)
    {
        if (characterIdx == WaveBreakerBootstrap.ValentineIndex &&
            valentinePortrait != null)
            return valentinePortrait;

        if (characterIdx == WaveBreakerBootstrap.ScarlettIndex)
        {
            Sprite scarlett = ResolveScarlettPortrait();
            if (scarlett != null) return scarlett;
        }

        return jakePortrait;
    }

    /// <summary>
    /// Potret Scarlett: pakai field scene kalau sudah diisi Setup Main Menu;
    /// kalau belum, muat sprite idle dari Resources/Scarlett (lalu
    /// Resources/Menu/scarlett_title sebagai cadangan).
    /// </summary>
    private Sprite ResolveScarlettPortrait()
    {
        if (scarlettPortrait != null) return scarlettPortrait;
        if (scarlettFallbackTried) return scarlettFallback;

        scarlettFallbackTried = true;

        Sprite[] sprites = Resources.LoadAll<Sprite>("Scarlett");
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite != null && sprite.name == "scarlett_idle_down_0")
            {
                scarlettFallback = sprite;
                break;
            }
        }

        if (scarlettFallback == null)
            scarlettFallback = Resources.Load<Sprite>("Menu/scarlett_title");

        return scarlettFallback;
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

    /// <summary>
    /// Menaruh sprite (mis. senjata) tepat di tengah posisi piksel surface,
    /// diskalakan seragam supaya muat di dalam kotak maxPixelWidth x
    /// maxPixelHeight. Pivot gagang dikoreksi lewat bounds.center.
    /// </summary>
    private void PlaceSpriteFitted(SpriteRenderer renderer, Sprite sprite, int order,
        int px, int py, float maxPixelWidth, float maxPixelHeight)
    {
        if (renderer == null) return;

        if (sprite == null)
        {
            renderer.enabled = false;
            return;
        }

        float spriteWidth = sprite.bounds.size.x;
        float spriteHeight = sprite.bounds.size.y;
        if (spriteWidth <= 0.0001f || spriteHeight <= 0.0001f)
        {
            renderer.enabled = false;
            return;
        }

        float fit = Mathf.Min(maxPixelWidth / spriteWidth, maxPixelHeight / spriteHeight);
        float scale = fit / pixelsPerUnit;
        Vector3 center = SurfaceToLocal(px, py);

        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        renderer.transform.localScale = new Vector3(scale, scale, 1f);
        renderer.transform.localPosition = center - sprite.bounds.center * scale;
        renderer.enabled = true;
    }

    /// <summary>
    /// Sprite senjata asli (side) untuk indeks 0 pistol, 1 shotgun, 2 rifle.
    /// Dimuat dari Resources/Weapon, sumber yang sama dengan
    /// WeaponController.ApplyLoadout saat run.
    /// </summary>
    private Sprite WeaponSpriteFor(int index)
    {
        if (index < 0 || index >= WeaponNames.Length) return null;

        LoadWeaponSprites();
        return weaponSprites != null && index < weaponSprites.Length
            ? weaponSprites[index]
            : null;
    }

    private void LoadWeaponSprites()
    {
        if (weaponSpritesTried) return;
        weaponSpritesTried = true;

        weaponSprites = new Sprite[WeaponNames.Length];

        string[] sideNames = { "pistol_side", "shotgun_side", "rifle_side" };

        Sprite[] sprites = Resources.LoadAll<Sprite>("Weapon");
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite == null) continue;

            string name = sprite.name;
            for (int w = 0; w < weaponSprites.Length; w++)
            {
                if (weaponSprites[w] != null) continue;
                if (name.StartsWith(sideNames[w]))
                    weaponSprites[w] = sprite;
            }
        }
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

    private static RectInt HowToPrevRect()
    {
        // Kluster paginasi rapat di tengah bottom bar: [<] HAL x/y [>]
        return new RectInt(132, NavButtonY, 22, NavButtonHeight);
    }

    private static RectInt HowToNextRect()
    {
        return new RectInt(206, NavButtonY, 22, NavButtonHeight);
    }

    /// <summary>Ganti halaman Cara Main (melingkari) dan mainkan ulang animasi baris.</summary>
    private void ChangeHowToPage(int delta)
    {
        int next = Wrap(howToPage + delta, HowToTitles.Length);
        if (next == howToPage) return;

        howToPage = next;
        screenShownAt = clock;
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
