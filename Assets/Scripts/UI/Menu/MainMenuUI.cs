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
        Options,
        Character,
        Weapon,
        Arena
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

    [Tooltip("8 frame idle Jake (idle_down_0..idle_down_7) dari sheet yang sama " +
             "dengan jakePortrait. Diisi otomatis oleh Tools > Wave Breaker > Setup Main Menu.")]
    [SerializeField] private Sprite[] jakeIdleFrames;

    [Tooltip("Sprite Valentine (valentine_idle_down_0) dari Resources/Valentine. " +
             "Dipakai untuk potret besar dan ikon Valentine di menu.")]
    [SerializeField] private Sprite valentinePortrait;

    [Tooltip("Sprite Rose (rose_idle_down_0) dari Resources/Rose. " +
             "Kalau kosong, menu memuatnya otomatis dari Resources saat Play.")]
    [SerializeField] private Sprite rosePortrait;

    [Tooltip("Sprite Scarlett (scarlett_idle_down_0) dari Resources/Scarlett. " +
             "Kalau kosong, menu memuatnya otomatis dari Resources saat Play.")]
    [SerializeField] private Sprite scarlettPortrait;

    private const int PanelWidth = 360;
    private const int PanelHeight = 200;

    // Judul
    private const int TitleTopY = 146;
    private const int TitleBottomY = 110;
    private const int SubtitleY = 92;
    private const int MenuFirstY = 76;
    private const int MenuPitch = 22;

    // Layar selection
    private const int InfoTopY = 148;
    private const int InfoPitch = 10;
    private const int CircleCenterY = 74;
    private const int CircleRadius = 10;
    private const int CircleRingRadius = 11;
    private const int CircleFirstX = 38;
    private const int CirclePitch = 44;
    private const int NoticeY = 44;

    // Kartu gambar arena di layar Pilih Arena (pengganti lingkaran): kartu
    // membentang selebar panel, gambar miniatur arena di bagian atas kartu.
    private const int ArenaCardBottomY = 82;
    private const int ArenaCardHeight = 88;
    private const int ArenaCardGap = 12;
    private const int ArenaDetailFirstY = 71;
    private const int ArenaDetailPitch = 10;

    private const int PortraitCenterX = 276;
    private const int PortraitCenterY = 104;
    private const int PortraitHeight = 96;
    // Garis pijakan kaki potret (bayangan elips & jangkar animasi idle).
    private const int PortraitFootY = PortraitCenterY - PortraitHeight / 2 + 2;
    private const int IconHeight = 13;

    // Animasi idle potret menu: 8 frame (idle_down_0..7), loop 1 detik.
    private const int MenuIdleFrameCount = 8;
    private const float MenuIdleFps = 8f;

    // Gembok prosedural di atas siluet karakter terkunci.
    private const int LockBadgePixelHeight = 28;
    private const int MiniLockPixelHeight = 9;

    // Kartu pilihan senjata di layar Pilih Senjata: kotak teks saja (tanpa
    // gambar senjata) di zona kiri panel (x18..230), sengaja berhenti
    // sebelum potret karakter di kanan supaya tidak bertumpuk.
    private const int WeaponCardBottomY = 44;
    private const int WeaponCardHeight = 44;
    private const int WeaponCardGap = 8;
    private const int WeaponCardsTotalWidth = 212;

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

    private static readonly string[] TitleLabels = { "MULAI", "CARA MAIN", "OPTIONS", "KELUAR" };
    private static readonly string[] CharacterNames = { "JAKE", "VALENTINE", "ROSE", "SCARLETT" };
    private static readonly string[] WeaponNames = { "PISTOL", "SHOTGUN", "RIFLE", "SNIPER" };

    /// <summary>Harga koin. 0 = gratis/bawaan, -1 = belum tersedia.</summary>
    private static readonly int[] CharacterPrices = { 0, 2000, 2500, 2500 };
    private static readonly int[] WeaponPrices = { 0, 1000, 1500, 2000 };

    private static readonly string[][] CharacterInfo =
    {
        new[] { "TANPA SKILL" },
        new[] { "ARWAH PENYERANG" },
        new[] { "BERJALAN CEPAT", "KECEPATAN +25%, MENUMPUK UPGRADE" },
        new[] { "GELOMBANG API TIAP TEMBAKAN KE-3", "BAKAR 3 DAMAGE PER DETIK SELAMA 3 DETIK" }
    };

    // 5 baris seragam untuk semua senjata: baris pertama trait, lalu 4 stat
    // yang angkanya mengikuti WeaponController.ApplyLoadout().
    private static readonly string[][] WeaponInfo =
    {
        new[] { "SENJATA SEIMBANG", "DAMAGE 1 PER PELURU", "TEMBAK 4.5 PER DETIK", "MAX AMMO 6", "RELOAD 1.5 DETIK" },
        new[] { "6 PELURU MENYEBAR", "DAMAGE 1 PER PELURU", "TEMBAK 1.3 PER DETIK", "MAX AMMO 4", "RELOAD 2 DETIK" },
        new[] { "TEMBAK SANGAT CEPAT", "DAMAGE 1 PER PELURU", "TEMBAK 10 PER DETIK", "MAX AMMO 15", "RELOAD 1.7 DETIK" },
        new[] { "PELURU MENEMBUS MUSUH", "DAMAGE 5 PER PELURU", "TEMBAK 0.9 PER DETIK", "MAX AMMO 4", "RELOAD 2.2 DETIK" }
    };

    // Rasio mini-bar perbandingan stat per senjata (damage, rate, ammo,
    // reload terbalik: reload tercepat = bar penuh). Maks tiap stat = 1.
    private static readonly float[][] WeaponBarRatios =
    {
        new[] { 0.2f, 0.45f, 0.4f, 1f },
        new[] { 0.2f, 0.13f, 0.27f, 0.29f },
        new[] { 0.2f, 1f, 1f, 0.71f },
        new[] { 1f, 0.09f, 0.27f, 0f },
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
        "MUSUH DAN BOS"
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
            "DURASI FASE = 90-170 DETIK",
            "BOS AKHIR = SEKITAR 20 MENIT",
            "#PROGRES",
            "BUNUH MUSUH = ORB XP DAN KOIN JATUH",
            "AMBIL ORB UNTUK NAIK LEVEL",
            "NAIK LEVEL = PILIH 1 DARI 3 UPGRADE",
            "KOIN DAN UNLOCK TERSIMPAN PERMANEN",
            "HIT MASUK = KEBAL 0.6 DETIK"
        },
        new[]
        {
            "#KARAKTER DAN SENJATA",
            "JAKE GRATIS = TANPA SKILL",
            "VALENTINE 2000 = ARWAH PENYERANG",
            "ARWAH: TIAP KILL / MAKS 6 / BOS KEBAL",
            "ROSE 2500 = BERJALAN CEPAT",
            "KECEPATAN +25% / MENUMPUK UPGRADE",
            "SCARLETT 2500 = GELOMBANG API",
            "TIAP TEMBAKAN KE-3 / BAKAR 3 DAMAGE PER DETIK",
            "PISTOL GRATIS = MAX AMMO 6",
            "SHOTGUN 1000 = MAX AMMO 4 / 6 PELURU SEBAR",
            "RIFLE 1500 = MAX AMMO 15 / TEMBAK CEPAT",
            "SNIPER 2000 = DAMAGE 5 / TEMBUS MUSUH",
            "HP DI HUD KIRI ATAS"
        },
        new[]
        {
            "#MUSUH",
            "LABA-LABA PEMBURU FASE 1+ = KEJAR DAN CAKAR",
            "PENYIHIR KUTUKAN FASE 2+ = JAGA JARAK / TEMBAK 3 ARAH",
            "RAKSASA LEMGO FASE 3+ = TANK SERUDUKAN DAN HENTAK",
            "HANTU PENYERGAP FASE 4+ = HILANG LALU MENEBAS",
            "#BOS",
            "MINI BOS FASE 5 = VEKTRA",
            "BOS TERAKHIR FASE 10 = RATU RACUN",
            "KALAHKAN BOS FASE 10 UNTUK MENANG",
            "TIMER FASE BERHENTI SELAMA BOS HIDUP",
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

    // Karakter terkunci di menu tampil sebagai siluet gelap kebiruan.
    private static readonly Color LockedSilhouetteColor = new Color(0.30f, 0.28f, 0.40f, 1f);
    private static readonly Color LockedIconTint = new Color(0.42f, 0.40f, 0.56f, 1f);

    private Camera cam;
    private GameObject content;
    private SpriteRenderer panelRenderer;
    private Texture2D panelTexture;
    private Sprite panelSprite;
    private SpriteRenderer portraitRenderer;
    private SpriteRenderer portraitLockRenderer;

    private SpriteRenderer[] characterIcons;
    private SpriteRenderer[] characterLockIcons;

    private PixelSurface surface;

    // Gembok prosedural (badge besar di potret & gembok mini di ikon).
    private Sprite lockBadgeSprite;
    private Sprite miniLockSprite;

    // Frame idle 8-frame per karakter (indeks = CharacterIndex).
    private Sprite[][] characterIdleFrames;
    private bool[] characterIdleFramesTried;

    // Potret Rose/Scarlett cadangan dari Resources kalau field scene belum diisi.
    private Sprite roseFallback;
    private bool roseFallbackTried;
    private Sprite scarlettFallback;
    private bool scarlettFallbackTried;

    // Sprite senjata asli (side) dari Resources/Weapon, sama dengan yang
    // dipegang player saat run.
    private Sprite[] weaponSprites;
    private bool weaponSpritesTried;

    private MenuScreen screen = MenuScreen.Title;
    private bool[] characterUnlocked;
    private bool[] weaponUnlocked;
    private bool[] arenaUnlocked;

    private int titleIndex;
    private int characterIndex;
    private int weaponIndex;
    private int arenaIndex;

    private bool hoverBack;
    private bool hoverNext;
    private bool hoverHowToPrev;
    private bool hoverHowToNext;

    // State layar Options (volume SFX).
    private float optionsVolume = 1f;
    private bool optionsHoverTest;
    private float sliderRepeatTimer;

    private int howToPage;

    private Vector2 lastMouseScreen;
    private bool hasMouseSample;
    private float lastAspect;

    private float clock;
    private float screenShownAt;
    private float noticeTimer;
    private float coinFlashTimer;
    private bool suppressGoToSound;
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
        arenaIndex = Mathf.Clamp(LoadoutSelection.ArenaIndex, 0, ArenaCatalog.Count - 1);

        BuildUnlockState();
        optionsVolume = GameAudio.MasterVolume;
        if (!arenaUnlocked[arenaIndex]) arenaIndex = 0;
        BuildContent();
        FitContent();
        if (cam != null) lastAspect = cam.aspect;
        Draw();
    }

    private void BuildUnlockState()
    {
        characterUnlocked = new bool[CharacterNames.Length];
        weaponUnlocked = new bool[WeaponNames.Length];
        arenaUnlocked = new bool[ArenaCatalog.Count];

        for (int i = 0; i < characterUnlocked.Length; i++)
            characterUnlocked[i] = PlayerUnlocks.IsCharacterUnlocked(i);

        for (int i = 0; i < weaponUnlocked.Length; i++)
            weaponUnlocked[i] = PlayerUnlocks.IsWeaponUnlocked(i);

        for (int i = 0; i < arenaUnlocked.Length; i++)
            arenaUnlocked[i] = PlayerUnlocks.IsArenaUnlocked(i);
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
        DestroySprite(ref lockBadgeSprite);
        DestroySprite(ref miniLockSprite);
    }

    private static void DestroySprite(ref Sprite sprite)
    {
        if (sprite == null) return;

        Texture2D texture = sprite.texture;
        Destroy(sprite);
        if (texture != null) Destroy(texture);
        sprite = null;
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

        // Gembok di atas siluet karakter yang masih terkunci (potret besar
        // dan pojok kanan bawah ikon mini).
        lockBadgeSprite = BuildLockBadgeSprite();
        miniLockSprite = BuildMiniLockSprite();

        portraitLockRenderer = CreateRenderer("CharacterPortraitLock", sortingOrder + 3, content.transform);
        portraitLockRenderer.enabled = false;

        characterLockIcons = new SpriteRenderer[CharacterNames.Length];
        for (int i = 0; i < characterLockIcons.Length; i++)
        {
            characterLockIcons[i] = CreateRenderer("CharacterIconLock" + i, sortingOrder + 3, content.transform);
            characterLockIcons[i].enabled = false;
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

            case MenuScreen.Options:
                if (back)
                {
                    GoTo(MenuScreen.Title);
                    return true;
                }

                // Kiri/kanan mengubah volume; ditahan = repeat tiap 0,08 dtk.
                bool leftHeld = keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed;
                bool rightHeld = keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed;
                if (leftHeld || rightHeld)
                {
                    sliderRepeatTimer -= Time.unscaledDeltaTime;
                    if (sliderRepeatTimer <= 0f)
                    {
                        AdjustOptionsVolume(rightHeld ? 0.05f : -0.05f);
                        sliderRepeatTimer = 0.08f;
                    }
                    return true;
                }

                sliderRepeatTimer = 0f;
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

            case MenuScreen.Arena:
                if (left || right)
                {
                    arenaIndex = Wrap(arenaIndex + (left ? -1 : 1), ArenaCatalog.Count);
                    noticeTimer = 0f;
                    return true;
                }

                if (confirm)
                {
                    ConfirmArena();
                    return true;
                }

                if (back)
                {
                    GoTo(MenuScreen.Weapon);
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
                    if (titleIndex != i)
                    {
                        titleIndex = i;
                        GameAudio.Play("ui_tick");
                    }
                    break;
                }
                break;

            case MenuScreen.HowTo:
                hoverBack = BackNavRect().Contains(point);
                hoverHowToPrev = HowToPrevRect().Contains(point);
                hoverHowToNext = HowToNextRect().Contains(point);
                break;

            case MenuScreen.Options:
                optionsHoverTest = OptionsTestButtonRect().Contains(point);
                UpdateNavHover(point);
                break;

            case MenuScreen.Character:
                for (int i = 0; i < CharacterNames.Length; i++)
                {
                    if (!CircleHitRect(i).Contains(point)) continue;
                    if (characterIndex != i)
                    {
                        characterIndex = i;
                        noticeTimer = 0f;
                        GameAudio.Play("ui_tick");
                    }
                    break;
                }

                UpdateNavHover(point);
                break;

            case MenuScreen.Weapon:
                for (int i = 0; i < WeaponNames.Length; i++)
                {
                    if (!WeaponCardRect(i).Contains(point)) continue;
                    if (weaponIndex != i)
                    {
                        weaponIndex = i;
                        noticeTimer = 0f;
                        GameAudio.Play("ui_tick");
                    }
                    break;
                }

                UpdateNavHover(point);
                break;

            case MenuScreen.Arena:
                for (int i = 0; i < ArenaCatalog.Count; i++)
                {
                    if (!ArenaCardRect(i).Contains(point)) continue;
                    if (arenaIndex != i)
                    {
                        arenaIndex = i;
                        noticeTimer = 0f;
                        GameAudio.Play("ui_tick");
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

            case MenuScreen.Options:
                if (OptionsTestButtonRect().Contains(point))
                {
                    GameAudio.Play("ui_buy");
                }
                else if (new RectInt(OptionsSliderRect().x - 4, OptionsSliderRect().y - 6,
                             OptionsSliderRect().width + 8, OptionsSliderRect().height + 12).Contains(point))
                {
                    RectInt track = OptionsSliderRect();
                    SetOptionsVolume((point.x - track.x) / (float)track.width);
                }
                else if (BackNavRect().Contains(point))
                {
                    GoTo(MenuScreen.Title);
                }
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
                    if (!WeaponCardRect(i).Contains(point)) continue;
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

            case MenuScreen.Arena:
                for (int i = 0; i < ArenaCatalog.Count; i++)
                {
                    if (!ArenaCardRect(i).Contains(point)) continue;
                    if (arenaIndex != i)
                    {
                        arenaIndex = i;
                        noticeTimer = 0f;
                    }
                    return;
                }

                if (BackNavRect().Contains(point))
                {
                    GoTo(MenuScreen.Weapon);
                    return;
                }

                if (NextNavRect().Contains(point)) ConfirmArena();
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
                GoTo(MenuScreen.Options);
                break;
            case 3:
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
                GoTo(MenuScreen.Arena);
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

        suppressGoToSound = true;
        GameAudio.Play("ui_buy");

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
            GoTo(MenuScreen.Arena);
        }
    }

    /// <summary>
    /// Pilih arena lalu mulai run baru. Arena terkunci tidak bisa dimulai;
    /// tampilkan syarat unlock-nya.
    /// </summary>
    private void ConfirmArena()
    {
        ArenaDefinition def = ArenaCatalog.Get(arenaIndex);
        if (def == null) return;

        if (arenaIndex >= 0 && arenaIndex < arenaUnlocked.Length && arenaUnlocked[arenaIndex])
        {
            LoadoutSelection.ArenaIndex = arenaIndex;
            BeginRun();
            return;
        }

        ArenaDefinition previous = arenaIndex > 0 ? ArenaCatalog.Get(arenaIndex - 1) : null;
        if (previous != null)
            ShowNotice("SELESAIKAN " + previous.DisplayName + " DULU");
        else
            ShowNotice("TERKUNCI");
    }

    private void ShowNotice(string text)
    {
        notice = text;
        noticeTimer = NoticeDuration;

        GameAudio.Play("ui_error");
    }

    private void GoTo(MenuScreen next)
    {
        if (transition != Transition.None || screen == next) return;

        if (suppressGoToSound) suppressGoToSound = false;
        else GameAudio.Play((int)next < (int)screen ? "ui_back" : "ui_click");

        pendingScreen = next;
        startRunAfterFade = false;
        transition = Transition.Out;
        transitionTimer = 0f;
    }

    private void BeginRun()
    {
        if (transition != Transition.None) return;

        GameAudio.Play("ui_confirm");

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
            case MenuScreen.Options:
                DrawOptions(surface);
                break;
            case MenuScreen.Character:
                DrawSelection(surface, true);
                break;
            case MenuScreen.Weapon:
                DrawSelection(surface, false);
                break;
            case MenuScreen.Arena:
                DrawArenaSelection(surface);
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
        if (portraitLockRenderer != null) SetRendererAlpha(portraitLockRenderer, alpha);
        if (characterIcons != null)
        {
            for (int i = 0; i < characterIcons.Length; i++)
                SetRendererAlpha(characterIcons[i], alpha);
        }

        if (characterLockIcons != null)
        {
            for (int i = 0; i < characterLockIcons.Length; i++)
                SetRendererAlpha(characterLockIcons[i], alpha);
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

        // Garis aksen gradasi di bawah judul dengan bulan sabit kecil di tengah.
        for (int x = -72; x <= 72; x++)
        {
            float u = (x + 72) / 144f;
            float fade = 1f - Mathf.Abs(u - 0.5f) * 2f;
            Color32 accent = LerpColor(new Color32(160, 42, 36, 255), new Color32(246, 196, 84, 255), u);
            accent.a = (byte)Mathf.RoundToInt(140f + 115f * fade);
            surface.Px(PanelWidth / 2 + x, 101, accent);
        }
        DrawCrescent(surface, PanelWidth / 2, 104, 4, PixelPalette.Gold, 1);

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

        // Tombol kotak di tengah: terpilih berbingkai emas + glow berdenyut,
        // lainnya panel redup. Bulan sabit di sisi panel terpilih bergerak pelan.
        const int panelH = 18;
        int panelW = width + 40;
        int panelX = PanelWidth / 2 - panelW / 2;
        int panelY = y - 4;

        if (selected)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(clock * 4f);
            surface.Fill(panelX - 2, panelY - 2, panelW + 4, panelH + 4,
                WithAlpha(new Color32(120, 80, 30, 255), reveal * (0.35f + 0.3f * pulse)));
        }

        surface.Fill(panelX, panelY, panelW, panelH,
            WithAlpha(selected ? PixelPalette.PanelLight : CardBack, reveal));
        surface.Frame(panelX, panelY, panelW, panelH,
            WithAlpha(selected ? PixelPalette.BorderBright : DimBorder, reveal));

        if (selected)
        {
            surface.Frame(panelX + 1, panelY + 1, panelW - 2, panelH - 2,
                WithAlpha(PixelPalette.Gold, reveal));

            int bobOff = Mathf.RoundToInt(Mathf.Sin(clock * 3f));
            DrawCrescent(surface, panelX + 9, y + 4 + bobOff, 6, WithAlpha(PixelPalette.Gold, reveal), 1);
            DrawCrescent(surface, panelX + panelW - 10, y + 4 + bobOff, 6, WithAlpha(PixelPalette.Gold, reveal), -1);
        }

        PixelFont.DrawShadowed(surface, label, leftX, y,
            WithAlpha(selected ? PixelPalette.Gold : DimText, reveal), PixelPalette.TextShadow, 2);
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
                BlitTitle(surface, layer, leftX + dx, y + dy, outline, false, -999f);
            }
        }

        // Sapuan kilau melintasi huruf setiap 4 detik.
        float sweepX = -20f + (Mathf.Repeat(clock, 4f) / 4f) * (width + 40f);
        BlitTitle(surface, layer, leftX, y, default, true, sweepX);
    }

    private static void BlitTitle(PixelSurface surface, PixelSurface layer,
        int ox, int oy, Color32 flat, bool gradient, float shineX)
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

                // Kilau berjalan: kolom huruf dekat posisi sapuan jadi lebih terang.
                Color32 pixelColor = color;
                if (gradient)
                {
                    float d = Mathf.Abs(lx - shineX);
                    if (d < 10f) pixelColor = LerpColor(pixelColor, shine, (1f - d / 10f) * 0.7f);
                }

                surface.Px(ox + lx, oy + ly, pixelColor);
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
    /// Latar title screen: gradasi langit + bintang berkelip, bulan darah
    /// berhalo di belakang judul, skyline pinus di horizon, kabut tipis,
    /// abu melayang lembut, dan vignette gelap di tepi.
    /// </summary>
    private void DrawTitleDecor(PixelSurface surface)
    {
        DrawSkyGradient(surface);
        DrawStarfield(surface);
        DrawBloodMoon(surface);
        DrawPineSkyline(surface);
        DrawFog(surface);
        DrawEmbers(surface);
        DrawVignette(surface);
    }

    /// <summary>Gradasi langit vertikal: ungu gelap di atas ke merah hangat di horizon.</summary>
    private static void DrawSkyGradient(PixelSurface surface)
    {
        var top = new Color32(10, 8, 20, 255);
        var bottom = new Color32(34, 22, 20, 255);

        for (int y = 0; y < PanelHeight; y++)
        {
            float t = y / (float)(PanelHeight - 1);
            surface.Fill(0, y, PanelWidth, 1, LerpColor(bottom, top, t));
        }
    }

    /// <summary>Bintang kecil deterministik yang berkelip pelan di langit atas.</summary>
    private void DrawStarfield(PixelSurface surface)
    {
        for (int i = 0; i < 40; i++)
        {
            int x = (i * 47 + 13) % PanelWidth;
            int y = 118 + (i * 29) % 76;
            float twinkle = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(clock * 1.3f + i * 1.7f));
            byte alpha = (byte)Mathf.RoundToInt(70f + 130f * twinkle);

            surface.Px(x, y, new Color32(210, 215, 235, alpha));
            if (i % 5 == 0) surface.Px(x + 1, y, new Color32(210, 215, 235, (byte)(alpha / 2)));
        }
    }

    /// <summary>Skyline pinus bergerigi di sepanjang bawah layar sebagai kedalaman latar.</summary>
    private static void DrawPineSkyline(PixelSurface surface)
    {
        int idx = 0;
        for (int x = -6; x < PanelWidth + 6; x += 13, idx++)
        {
            int h = 12 + (idx * 37) % 10;
            DrawPine(surface, x, 0, h);
        }
    }

    /// <summary>Bulan darah: lingkaran merah bertingkat yang berdenyut pelan, dengan halo putus-putus berputar.</summary>
    private void DrawBloodMoon(PixelSurface surface)
    {
        int cx = PanelWidth / 2;
        int cy = 132;
        int pulse = Mathf.RoundToInt(Mathf.Sin(clock * 0.9f));
        int radius = 40 + pulse;

        // Glow luar tipis.
        DrawDisc(surface, cx, cy, radius + 5, new Color32(70, 14, 18, 40));
        DrawDisc(surface, cx, cy, radius + 2, new Color32(96, 20, 24, 60));

        // Bulan gelap dengan tepi menyala.
        DrawDisc(surface, cx, cy, radius, new Color32(52, 14, 20, 255));
        DrawRing(surface, cx, cy, radius, 2, new Color32(150, 34, 40, 255));
        DrawRing(surface, cx, cy, radius + 1, 1, new Color32(200, 56, 60, 200));

        // Halo putus-putus yang berputar pelan mengelilingi bulan.
        int haloR = radius + 9;
        int haloOffset = Mathf.FloorToInt(clock * 20f);
        for (int deg = 0; deg < 360; deg += 3)
        {
            if ((deg + haloOffset) % 36 >= 18) continue;

            float a = (deg + haloOffset) * Mathf.Deg2Rad;
            int hx = cx + Mathf.RoundToInt(Mathf.Cos(a) * haloR);
            int hy = cy + Mathf.RoundToInt(Mathf.Sin(a) * haloR);
            surface.Px(hx, hy, new Color32(214, 140, 90, 110));
        }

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
        const int count = 10;

        for (int i = 0; i < count; i++)
        {
            float speed = 5f + (i % 5) * 2.5f;
            float y = Mathf.Repeat(16f + i * 11f + clock * speed, 170f);
            float x = 18f + Mathf.Repeat(i * 47f + Mathf.Sin(clock * 0.6f + i) * 9f, 324f);

            float fade = Mathf.Clamp01(1f - y / 170f);
            byte alpha = (byte)Mathf.RoundToInt(25 + 65 * fade);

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

        // Panggung potret di kanan: cahaya lembut + bayangan kaki. Karakter
        // yang belum terbuka memakai panggung kebiruan dan siluet gelap.
        DrawPortraitStage(surface, characters && !isUnlocked);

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

        if (characters)
        {
            for (int i = 0; i < names.Length; i++)
                DrawCircleCard(surface, i, i == selected, unlocked[i], true);
        }
        else
        {
            // Senjata memakai kartu gambar lebar seperti kartu arena.
            for (int i = 0; i < names.Length; i++)
                DrawWeaponCard(surface, i, i == selected, unlocked[i]);
        }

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
            if (characters)
            {
                PixelFont.DrawCentered(surface, notice, PanelWidth / 2, NoticeY,
                    ErrorRed, 2, true);
            }
            else
            {
                // Kartu senjata menempati area notice lama: tampilkan kecil
                // dengan backing panel tepat di atas kartu.
                int noticeWidth = PixelFont.Measure(notice, 1) + 10;
                int noticeX = PanelWidth / 2 - noticeWidth / 2;
                surface.Fill(noticeX, 92, noticeWidth, 9, new Color32(22, 18, 16, 220));
                surface.Frame(noticeX, 92, noticeWidth, 9, ErrorRed);
                PixelFont.DrawCentered(surface, notice, PanelWidth / 2, 93,
                    ErrorRed, 1, true);
            }
        }
    }

    // ------------------------------------------------------------------
    // Options (volume SFX; tersimpan permanen di PlayerPrefs via GameAudio)
    // ------------------------------------------------------------------

    private static RectInt OptionsSliderRect()
    {
        return new RectInt(150, 118, 108, 6);
    }

    private static RectInt OptionsTestButtonRect()
    {
        return new RectInt(120, 76, 120, 18);
    }

    private void SetOptionsVolume(float value)
    {
        optionsVolume = Mathf.Clamp01(value);
        GameAudio.SetMasterVolume(optionsVolume);
        GameAudio.Play("ui_tick");
    }

    private void AdjustOptionsVolume(float delta)
    {
        SetOptionsVolume(optionsVolume + delta);
    }

    private void DrawOptions(PixelSurface surface)
    {
        DrawFog(surface);
        DrawVignette(surface);

        PixelFont.DrawShadowed(surface, "OPTIONS",
            NavButtonMargin, 186, PixelPalette.Text, PixelPalette.TextShadow, 2);
        surface.Fill(NavButtonMargin, 181, PanelWidth - NavButtonMargin * 2, 1, DividerColor);
        DrawCoinLabel(surface);

        // Panel tengah berisi kontrol volume.
        const int panelX = 52;
        const int panelY = 56;
        const int panelW = 256;
        const int panelH = 84;
        surface.Fill(panelX, panelY, panelW, panelH, CardBack);
        surface.Frame(panelX, panelY, panelW, panelH, DimBorder);

        PixelFont.DrawShadowed(surface, "VOLUME SFX", panelX + 18, 122,
            Cream, PixelPalette.TextShadow, 2);

        RectInt track = OptionsSliderRect();
        surface.Fill(track.x, track.y, track.width, track.height, new Color32(40, 34, 28, 255));

        int fillW = Mathf.RoundToInt(track.width * optionsVolume);
        if (fillW > 0)
            surface.Fill(track.x, track.y, fillW, track.height, PixelPalette.Gold);

        int knobX = Mathf.Clamp(track.x + fillW - 3, track.x - 3, track.x + track.width - 3);
        surface.Fill(knobX, track.y - 3, 6, 12, PixelPalette.Gold);
        surface.Frame(knobX, track.y - 3, 6, 12, new Color32(42, 28, 18, 255));

        string percent = Mathf.RoundToInt(optionsVolume * 100f) + "%";
        PixelFont.DrawShadowed(surface, percent, track.x + track.width + 8, 120,
            Cream, PixelPalette.TextShadow, 1);

        surface.Fill(panelX + 18, panelY + 48, panelW - 36, 1, DividerColor);

        RectInt testRect = OptionsTestButtonRect();
        surface.Fill(testRect.x, testRect.y, testRect.width, testRect.height,
            optionsHoverTest ? CardBackSelected : CardBack);
        surface.Frame(testRect.x, testRect.y, testRect.width, testRect.height,
            optionsHoverTest ? PixelPalette.Gold : DimBorder);
        PixelFont.DrawCentered(surface, "DENGAR TES", testRect.x + testRect.width / 2, testRect.y + 6,
            optionsHoverTest ? PixelPalette.Gold : Cream, 1, true);

        PixelFont.DrawCentered(surface, "TERSIMPAN OTOMATIS", PanelWidth / 2, panelY + 8,
            DimText, 1, true);

        DrawBottomBar(surface);
        DrawNavButton(surface, BackNavRect(), "KEMBALI", hoverBack, true);

        PixelFont.DrawCentered(surface, "KIRI/KANAN UBAH VOLUME   ESC KEMBALI",
            PanelWidth / 2, BarHeight + 4, DimText, 1, true);
    }

    // ------------------------------------------------------------------
    // Arena Selection (chapter arena: unlock permanen setelah menang)
    // ------------------------------------------------------------------

    private void DrawArenaSelection(PixelSurface surface)
    {
        int count = ArenaCatalog.Count;
        if (count <= 0) return;

        DrawFog(surface);
        DrawVignette(surface);

        PixelFont.DrawShadowed(surface, "PILIH ARENA",
            NavButtonMargin, 186, PixelPalette.Text, PixelPalette.TextShadow, 2);
        surface.Fill(NavButtonMargin, 181, PanelWidth - NavButtonMargin * 2, 1, DividerColor);

        int selected = Mathf.Clamp(arenaIndex, 0, count - 1);
        ArenaDefinition def = ArenaCatalog.Get(selected);
        bool isUnlocked = selected < arenaUnlocked.Length && arenaUnlocked[selected];

        // Pilihan arena berbentuk kartu gambar besar (miniatur arena asli).
        for (int i = 0; i < count; i++)
            DrawArenaCard(surface, i, i == selected, i < arenaUnlocked.Length && arenaUnlocked[i]);

        // Detail arena terpilih di bawah kartu. Baris pertama dari InfoLines
        // dilewati karena tema sudah tertulis di dalam kartu; arena terkunci
        // menampilkan syarat unlock-nya menggantikan baris kedua.
        string[] info = def != null ? def.InfoLines : null;
        int start = info != null && info.Length > 1 && info[0] == def.ThemeName ? 1 : 0;
        string line1 = info != null && info.Length > start ? info[start] : null;
        string line2 = info != null && info.Length > start + 1 ? info[start + 1] : null;

        if (!isUnlocked)
        {
            ArenaDefinition previous = selected > 0 ? ArenaCatalog.Get(selected - 1) : null;
            line2 = previous != null
                ? "KUNCI: SELESAIKAN " + previous.DisplayName
                : "TERKUNCI";
        }
        else if (string.IsNullOrEmpty(line2) && def != null && def.PillarCount > 0)
        {
            line2 = def.PillarCount + " PILAR";
        }

        if (!string.IsNullOrEmpty(line1))
            PixelFont.DrawCentered(surface, line1, PanelWidth / 2, ArenaDetailFirstY,
                Cream, 1, true);
        if (!string.IsNullOrEmpty(line2))
            PixelFont.DrawCentered(surface, line2, PanelWidth / 2,
                ArenaDetailFirstY - ArenaDetailPitch,
                isUnlocked ? DimText : ErrorRed, 1, true);

        DrawBottomBar(surface);

        string nextLabel = isUnlocked ? "MULAI" : "TERKUNCI";
        DrawNavButton(surface, BackNavRect(), "KEMBALI", hoverBack, true);
        DrawNavButton(surface, NextNavRect(), nextLabel, hoverNext, isUnlocked);

        string hint = isUnlocked
            ? "ENTER MULAI   ESC KEMBALI"
            : "KALAHKAN BOS ARENA SEBELUMNYA UNTUK MEMBUKA   ESC KEMBALI";
        PixelFont.DrawCentered(surface, hint, PanelWidth / 2, BarHeight + 4, DimText, 1, true);

        if (noticeTimer > 0f && !string.IsNullOrEmpty(notice))
        {
            // Skala 1 di y=47 supaya tidak menabrak dua baris detail di atasnya.
            PixelFont.DrawCentered(surface, notice, PanelWidth / 2, 47,
                ErrorRed, 1, true);
        }
    }

    /// <summary>
    /// Satu kartu pilihan arena: gambar miniatur arena di bagian atas, nama
    /// dan tema di bawahnya. Terpilih = border emas berdenyut; terkunci =
    /// gambar digelapkan dengan gembok besar di tengah.
    /// </summary>
    private void DrawArenaCard(PixelSurface surface, int index, bool selected, bool unlocked)
    {
        ArenaDefinition def = ArenaCatalog.Get(index);
        if (def == null) return;

        RectInt rect = ArenaCardRect(index);

        if (selected)
        {
            surface.Fill(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4,
                new Color32(120, 80, 30, 70));
        }

        Color32 border = selected
            ? (Mathf.Sin(clock * 4.2f) > 0f ? PixelPalette.Gold : PixelPalette.RedLight)
            : DimBorder;
        surface.Fill(rect.x, rect.y, rect.width, rect.height, border);

        Color32 back = !unlocked
            ? new Color32(24, 26, 40, 255)
            : selected ? CardBackSelected : CardBack;
        surface.Fill(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4, back);
        surface.Frame(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4,
            new Color32(90, 72, 50, 180));

        // Gambar arena: inset 5 px, label di bawahnya setinggi 27 px.
        var image = new RectInt(rect.x + 5, rect.y + 27, rect.width - 10, rect.height - 32);
        DrawArenaPreview(surface, def, image, unlocked);

        if (!unlocked)
        {
            DrawBigLock(surface,
                image.x + image.width / 2,
                image.y + image.height / 2);
        }

        surface.Fill(rect.x + 5, rect.y + 25, rect.width - 10, 1, DividerColor);

        int centerX = rect.x + rect.width / 2;
        Color32 nameColor = !unlocked ? DimText
            : selected ? PixelPalette.Gold : Cream;
        PixelFont.DrawCentered(surface, def.DisplayName ?? string.Empty, centerX,
            rect.y + 5, nameColor, 2, true);

        Color32 themeColor = unlocked && selected ? Cream : DimText;
        PixelFont.DrawCentered(surface, def.ThemeName ?? string.Empty, centerX,
            rect.y + 18, themeColor, 1, true);
    }

    /// <summary>
    /// Miniatur arena dilihat dari atas, digambar dari data asli def:
    /// lantai ubin berpola sesuai warna tema, dinding tepi, pilar dan batu
    /// pada posisi aslinya yang diskalakan ke rect gambar. Arena terkunci
    /// memakai palet yang digelapkan ke arah biru.
    /// </summary>
    private static void DrawArenaPreview(PixelSurface surface, ArenaDefinition def,
        RectInt rect, bool unlocked)
    {
        if (def == null || rect.width < 8 || rect.height < 8) return;

        Color32 P(Color32 color) => !unlocked ? DarkenForLock(color) : color;

        bool dusk = def.Index == 0;

        Color32 floorA = P(ShadeColor(def.BackgroundColor, 3.0f));
        Color32 floorB = P(ShadeColor(def.BackgroundColor, 2.35f));
        Color32 wall = P(ShadeColor(def.BackgroundColor, 3.4f));
        Color32 wallTop = P(ShadeColor(def.BackgroundColor, 4.4f));
        Color32 pillarBase = P(dusk ? new Color32(92, 86, 116, 255) : new Color32(150, 104, 68, 255));
        Color32 pillarHi = P(dusk ? new Color32(150, 146, 176, 255) : new Color32(196, 158, 110, 255));
        Color32 pillarDark = P(dusk ? new Color32(40, 34, 52, 255) : new Color32(84, 56, 38, 255));
        Color32 rockBase = P(dusk ? new Color32(104, 98, 128, 255) : new Color32(132, 92, 60, 255));
        Color32 rockHi = P(dusk ? new Color32(140, 134, 164, 255) : new Color32(170, 126, 88, 255));

        const int wallT = 4;

        // Dinding tepi, lalu lantai di dalamnya.
        surface.Fill(rect.x, rect.y, rect.width, rect.height, wall);
        surface.Fill(rect.x, rect.y + rect.height - wallT, rect.width, wallT, wallTop);

        int fx = rect.x + wallT;
        int fy = rect.y + wallT;
        int fw = rect.width - wallT * 2;
        int fh = rect.height - wallT * 2;
        if (fw <= 0 || fh <= 0) return;

        surface.Fill(fx, fy, fw, fh, floorB);

        const int tile = 8;
        for (int ty = fy; ty < fy + fh; ty += tile)
        {
            for (int tx = fx; tx < fx + fw; tx += tile)
            {
                if ((((tx - fx) / tile) + ((ty - fy) / tile)) % 2 != 0) continue;
                surface.Fill(tx, ty, Mathf.Min(tile, fx + fw - tx),
                    Mathf.Min(tile, fy + fh - ty), floorA);
            }
        }

        float sizeX = Mathf.Max(1f, def.Size.x);
        float sizeY = Mathf.Max(1f, def.Size.y);

        int MapX(Vector2 pos)
        {
            float t = Mathf.Clamp01((pos.x - (def.Center.x - def.Size.x * 0.5f)) / sizeX);
            return fx + Mathf.RoundToInt(t * (fw - 1));
        }

        int MapY(Vector2 pos)
        {
            float t = Mathf.Clamp01((pos.y - (def.Center.y - def.Size.y * 0.5f)) / sizeY);
            return fy + Mathf.RoundToInt(t * (fh - 1));
        }

        // Batu: bongkahan kecil 6x4 dengan puncak terang.
        if (def.Rocks != null)
        {
            for (int i = 0; i < def.Rocks.Length; i++)
            {
                Vector2 pos = def.RockPosition(i);
                int rx = Mathf.Clamp(MapX(pos) - 3, fx, fx + fw - 6);
                int ry = Mathf.Clamp(MapY(pos) - 2, fy, fy + fh - 4);

                surface.Fill(rx, ry, 6, 4, pillarDark);
                surface.Fill(rx + 1, ry + 1, 4, 2, rockBase);
                surface.Fill(rx + 1, ry + 2, 4, 1, rockHi);
            }
        }

        // Pilar: kotak lebih besar dengan sisi terang dan bayangan bawah.
        if (def.Pillars != null)
        {
            int pw = Mathf.Max(7, fw / 16);
            int ph = Mathf.Max(6, fh / 8);

            for (int i = 0; i < def.Pillars.Length; i++)
            {
                Vector2 pos = def.PillarPosition(i);
                int px = Mathf.Clamp(MapX(pos) - pw / 2, fx, fx + fw - pw);
                int py = Mathf.Clamp(MapY(pos) - ph / 2, fy, fy + fh - ph);

                surface.Fill(px, py, pw, ph, pillarDark);
                surface.Fill(px + 1, py + 1, pw - 2, ph - 2, pillarBase);
                surface.Fill(px + 1, py + ph - 2, pw - 2, 1, pillarHi);
                surface.Fill(px + 1, py + ph - 3, 1, ph - 3, pillarHi);
                surface.Fill(px + 1, py + 1, pw - 2, 1, pillarDark);
            }
        }

        // Dekorasi tema di pojok kanan atas lantai.
        if (dusk)
        {
            DrawCrescent(surface, fx + fw - 11, fy + fh - 9, 6, P(PixelPalette.Gold), 1);
            surface.Px(fx + fw - 24, fy + fh - 6, P(Cream));
            surface.Px(fx + fw - 19, fy + fh - 13, P(Cream));
        }
        else if (def.Index == 1)
        {
            int sunX = fx + fw - 11;
            int sunY = fy + fh - 9;
            DrawDisc(surface, sunX, sunY, 5, P(new Color32(246, 190, 90, 255)));
            DrawDisc(surface, sunX, sunY, 3, P(new Color32(255, 220, 140, 255)));

            // Garis bukit pasir di bagian bawah lantai.
            Color32 dune = P(new Color32(150, 70, 44, 255));
            surface.Fill(fx + 3, fy + 2, fw / 3, 1, dune);
            surface.Fill(fx + fw / 2, fy + 4, fw / 3, 1, dune);
        }
    }

    /// <summary>Gembok besar (piringan gelap + badan gembok emas) untuk preview arena terkunci.</summary>
    private static void DrawBigLock(PixelSurface surface, int cx, int cy)
    {
        DrawDisc(surface, cx, cy + 3, 16, new Color32(18, 16, 24, 235));
        DrawRing(surface, cx, cy + 3, 16, 1, new Color32(158, 118, 54, 240));

        Color32 outline = new Color32(42, 28, 18, 255);
        Color32 gold = new Color32(244, 196, 84, 255);
        Color32 goldLight = new Color32(255, 228, 142, 255);
        Color32 goldDark = new Color32(186, 132, 48, 255);
        Color32 keyhole = new Color32(44, 30, 20, 255);
        Color32 steel = new Color32(146, 152, 170, 255);
        Color32 steelDark = new Color32(88, 92, 108, 255);

        int bx = cx - 13;
        int by = cy - 11;
        const int bw = 26;
        const int bh = 17;

        // Shackle di atas badan gembok.
        surface.Fill(bx + 4, by + bh, 4, 6, steelDark);
        surface.Fill(bx + bw - 8, by + bh, 4, 6, steelDark);
        surface.Fill(bx + 4, by + bh + 4, bw - 8, 4, outline);
        surface.Fill(bx + 5, by + bh + 5, bw - 10, 2, steel);
        surface.Fill(bx + 5, by + bh, 1, 5, steel);

        // Badan gembok.
        surface.Fill(bx, by, bw, bh, outline);
        surface.Fill(bx + 2, by + 2, bw - 4, bh - 4, gold);
        surface.Fill(bx + 2, by + bh - 5, bw - 4, 3, goldLight);
        surface.Fill(bx + 2, by + bh - 3, bw - 4, 1, goldDark);
        surface.Fill(bx + bw - 4, by + 2, 2, bh - 4, goldDark);

        // Lubang kunci.
        surface.Fill(cx - 1, cy - 4, 3, 6, keyhole);
        DrawDisc(surface, cx, cy + 3, 2, keyhole);
    }

    private static Color32 ShadeColor(Color32 color, float factor)
    {
        return new Color32(
            (byte)Mathf.RoundToInt(Mathf.Clamp(color.r * factor, 0f, 255f)),
            (byte)Mathf.RoundToInt(Mathf.Clamp(color.g * factor, 0f, 255f)),
            (byte)Mathf.RoundToInt(Mathf.Clamp(color.b * factor, 0f, 255f)),
            255);
    }

    /// <summary>Versi gelap kebiruan dari sebuah warna untuk arena yang masih terkunci.</summary>
    private static Color32 DarkenForLock(Color32 color)
    {
        const float keep = 0.38f;
        const float mix = 1f - keep;
        return new Color32(
            (byte)Mathf.RoundToInt(color.r * keep + 38f * mix),
            (byte)Mathf.RoundToInt(color.g * keep + 42f * mix),
            (byte)Mathf.RoundToInt(color.b * keep + 66f * mix),
            255);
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

            // Senjata: mini-bar perbandingan di sebelah kanan baris stat
            // (baris ke-0 adalah trait, baris berikutnya stat numerik).
            if (!characters && i > 0 && selected >= 0 && selected < WeaponBarRatios.Length &&
                i - 1 < WeaponBarRatios[selected].Length)
            {
                int barX = NavButtonMargin + PixelFont.Measure(info[i], 1) + 6;
                int barY = InfoTopY - i * InfoPitch + 1;
                const int barW = 40;

                surface.Fill(barX, barY, barW, 3, new Color32(40, 34, 28, 255));
                int fillW = Mathf.Max(3, Mathf.RoundToInt(barW * WeaponBarRatios[selected][i - 1]));
                surface.Fill(barX, barY, Mathf.Min(barW, fillW), 3,
                    unlocked ? PixelPalette.Gold : DimText);
            }
        }

        // Badge harga dengan ikon koin, selalu terlihat supaya pemain tahu
        // apa yang bisa dibeli. Di layar senjata badge duduk di baris
        // tersendiri tepat di bawah nama terpilih (y158) supaya tidak
        // terjepit antara info dan kartu pilihan.
        int badgeY = characters ? InfoTopY - info.Length * InfoPitch - 5 : 158;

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

    /// <summary>
    /// Satu kotak pilihan senjata (gaya 20 Minutes Till Dawn): teks saja
    /// tanpa gambar senjata — nama di atas garis, status/harga di bawahnya.
    /// Terpilih = border emas berdenyut; terkunci = teks meredup.
    /// </summary>
    private void DrawWeaponCard(PixelSurface surface, int index, bool selected, bool unlocked)
    {
        RectInt rect = WeaponCardRect(index);

        if (selected)
        {
            surface.Fill(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4,
                new Color32(120, 80, 30, 70));
        }

        Color32 border = selected
            ? (Mathf.Sin(clock * 4.2f) > 0f ? PixelPalette.Gold : PixelPalette.RedLight)
            : DimBorder;
        surface.Fill(rect.x, rect.y, rect.width, rect.height, border);

        Color32 back = !unlocked
            ? new Color32(24, 26, 40, 255)
            : selected ? CardBackSelected : CardBack;
        surface.Fill(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4, back);
        surface.Frame(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4,
            new Color32(90, 72, 50, 180));

        int centerX = rect.x + rect.width / 2;

        Color32 nameColor = !unlocked ? DimText
            : selected ? PixelPalette.Gold : Cream;
        PixelFont.DrawCentered(surface, WeaponNames[index], centerX,
            rect.y + 29, nameColor, 1, true);

        surface.Fill(rect.x + 5, rect.y + 22, rect.width - 10, 1, DividerColor);

        int price = WeaponPrices[index];
        string status = unlocked ? "TERBUKA" : price > 0 ? "HARGA " + price : "TERKUNCI";
        Color32 statusColor = unlocked ? DimText
            : price > 0 ? PixelPalette.Gold : DimText;
        PixelFont.DrawCentered(surface, status, centerX,
            rect.y + 11, statusColor, 1, true);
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
        // Ikon Jake/Valentine/Rose/Scarlett memakai sprite asli lewat
        // SpriteRenderer (terkunci = siluet gelap + gembok mini), jadi tidak
        // perlu menggambar apa pun di surface.
        if (characters && CharacterSpriteAvailable(variant)) return;

        if (!unlocked)
        {
            DrawLock(surface, cx - 4, cy - 4);
            return;
        }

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
                : variant == 2 ? new Color32(72, 132, 84, 255)
                : variant == 3 ? new Color32(142, 48, 46, 255)
                : new Color32(72, 132, 84, 255);
            Color32 pants = variant == 1 ? new Color32(96, 102, 114, 255)
                : variant == 2 ? new Color32(54, 44, 70, 255)
                : variant == 3 ? new Color32(62, 34, 32, 255)
                : new Color32(66, 50, 38, 255);
            Color32 hair = variant == 1 ? new Color32(168, 168, 176, 255)
                : variant == 2 ? new Color32(112, 72, 140, 255)
                : variant == 3 ? new Color32(214, 170, 96, 255)
                : new Color32(112, 72, 46, 255);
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
    /// Panggung potret di sisi kanan: cahaya lembut di belakang karakter
    /// (hangat kalau terbuka, kebiruan kalau terkunci) dan bayangan elips di
    /// bawah kaki supaya karakter terlihat berdiri, bukan melayang. Digambar
    /// di surface panel, jadi selalu berada di belakang SpriteRenderer potret.
    /// </summary>
    private static void DrawPortraitStage(PixelSurface surface, bool locked)
    {
        Color32 outer = locked ? new Color32(40, 44, 78, 84) : new Color32(78, 34, 26, 80);
        Color32 mid = locked ? new Color32(52, 58, 100, 96) : new Color32(104, 46, 32, 92);
        Color32 inner = locked ? new Color32(68, 74, 122, 104) : new Color32(128, 60, 38, 96);

        int glowY = PortraitCenterY + 4;
        DrawEllipse(surface, PortraitCenterX, glowY, 54, 56, outer);
        DrawEllipse(surface, PortraitCenterX, glowY, 43, 46, mid);
        DrawEllipse(surface, PortraitCenterX, glowY, 31, 34, inner);

        DrawEllipse(surface, PortraitCenterX, PortraitFootY - 1, 21, 4, new Color32(10, 8, 12, 150));
        DrawEllipse(surface, PortraitCenterX, PortraitFootY - 1, 13, 2, new Color32(6, 5, 8, 190));
    }

    private static void DrawEllipse(PixelSurface surface, int cx, int cy,
        int rx, int ry, Color32 color)
    {
        if (rx <= 0 || ry <= 0) return;

        for (int y = -ry; y <= ry; y++)
        {
            float t = 1f - (float)(y * y) / (ry * ry);
            if (t < 0f) continue;

            int span = Mathf.RoundToInt(rx * Mathf.Sqrt(t));
            surface.Fill(cx - span, cy + y, span * 2 + 1, 1, color);
        }
    }

    /// <summary>
    /// Gembok badge (28x28) yang menimpa potret besar karakter terkunci:
    /// piringan gelap bergaris emas dengan gembok emas di tengah.
    /// </summary>
    private Sprite BuildLockBadgeSprite()
    {
        var surface = new PixelSurface(28, 28);

        DrawDisc(surface, 14, 14, 13, new Color32(214, 160, 70, 46));
        DrawDisc(surface, 14, 14, 12, new Color32(20, 16, 14, 222));
        DrawRing(surface, 14, 14, 12, 1, new Color32(158, 118, 54, 240));

        Color32 outline = new Color32(42, 28, 18, 255);
        Color32 gold = new Color32(244, 196, 84, 255);
        Color32 goldLight = new Color32(255, 228, 142, 255);
        Color32 goldDark = new Color32(186, 132, 48, 255);
        Color32 keyhole = new Color32(44, 30, 20, 255);
        Color32 steel = new Color32(146, 152, 170, 255);
        Color32 steelLight = new Color32(212, 218, 234, 255);
        Color32 steelDark = new Color32(88, 92, 108, 255);

        const int lx = 7;
        const int ly = 5;

        // Badan gembok (14x11) dengan outline 1 px.
        surface.Fill(lx, ly, 14, 11, outline);
        surface.Fill(lx + 1, ly + 1, 12, 9, gold);
        surface.Fill(lx + 1, ly + 8, 12, 2, goldLight);
        surface.Fill(lx + 1, ly + 1, 12, 1, goldDark);
        surface.Fill(lx + 12, ly + 1, 1, 9, goldDark);

        // Lubang kunci.
        surface.Fill(lx + 6, ly + 5, 3, 3, keyhole);
        surface.Fill(lx + 7, ly + 2, 1, 3, keyhole);

        // Gagang gembok melengkung (tinggi total 18 px).
        surface.Fill(lx + 2, ly + 11, 3, 6, steel);
        surface.Fill(lx + 9, ly + 11, 3, 6, steel);
        surface.Fill(lx + 3, ly + 16, 8, 2, steel);
        surface.Fill(lx + 2, ly + 12, 1, 5, steelLight);
        surface.Fill(lx + 3, ly + 17, 6, 1, steelLight);
        surface.Fill(lx + 4, ly + 11, 1, 5, steelDark);
        surface.Fill(lx + 9, ly + 11, 1, 5, steelDark);

        return surface.ToSprite(pixelsPerUnit, "CharacterLockBadge");
    }

    /// <summary>Gembok kecil (9x9) di pojok kanan bawah ikon karakter terkunci.</summary>
    private Sprite BuildMiniLockSprite()
    {
        var surface = new PixelSurface(9, 9);

        Color32 outline = new Color32(42, 28, 18, 255);
        Color32 gold = new Color32(244, 196, 84, 255);
        Color32 goldLight = new Color32(255, 228, 142, 255);
        Color32 keyhole = new Color32(44, 30, 20, 255);
        Color32 steel = new Color32(188, 194, 212, 255);
        Color32 steelDark = new Color32(108, 112, 128, 255);

        // Badan gembok (9x6) dengan outline 1 px.
        surface.Fill(0, 0, 9, 6, outline);
        surface.Fill(1, 1, 7, 4, gold);
        surface.Fill(1, 4, 7, 1, goldLight);
        surface.Fill(4, 2, 1, 2, keyhole);

        // Gagang gembok.
        surface.Fill(2, 6, 2, 2, steelDark);
        surface.Fill(5, 6, 2, 2, steelDark);
        surface.Fill(3, 7, 3, 2, steel);
        surface.Fill(2, 6, 1, 2, steel);
        surface.Fill(5, 6, 1, 2, steelDark);

        return surface.ToSprite(pixelsPerUnit, "CharacterLockMini");
    }

    /// <summary>
    /// Menaruh potret karakter besar beranimasi idle (8 frame) di sisi kanan,
    /// sesuai referensi 20 Minutes Till Dawn. Tampil di layar karakter (kalau
    /// terkunci menjadi siluet gelap + gembok) dan layar senjata. Ikon mini di
    /// lingkaran pilihan memakai frame pertama karakter yang sama.
    /// </summary>
    private void UpdatePortrait()
    {
        bool selectionScreen = screen == MenuScreen.Character || screen == MenuScreen.Weapon;
        bool characterScreen = screen == MenuScreen.Character;

        int portraitCharacter = -1;
        if (screen == MenuScreen.Weapon)
            portraitCharacter = Mathf.Clamp(LoadoutSelection.CharacterIndex, 0, CharacterNames.Length - 1);
        else if (characterScreen)
            portraitCharacter = characterIndex;

        bool portraitLocked = characterScreen &&
            portraitCharacter >= 0 && portraitCharacter < characterUnlocked.Length &&
            !characterUnlocked[portraitCharacter];

        int bob = Mathf.RoundToInt(Mathf.Sin(clock * 2.2f) * 1.2f);
        int footY = PortraitFootY + bob;

        if (portraitRenderer != null)
        {
            Sprite[] frames = selectionScreen ? IdleFramesFor(portraitCharacter) : null;
            if (frames == null || frames.Length == 0)
            {
                portraitRenderer.enabled = false;
            }
            else
            {
                // Tiap karakter beda fase supaya tidak bergerak serempak.
                int frameOffset = Mathf.Max(0, portraitCharacter) * 2;
                int frameIndex = Wrap(
                    Mathf.FloorToInt(clock * MenuIdleFps + frameOffset), frames.Length);

                Sprite reference = frames[0] != null ? frames[0] : frames[frameIndex];
                Sprite frame = frames[frameIndex] != null ? frames[frameIndex] : reference;

                PlaceSpriteAnchored(portraitRenderer, frame, reference, sortingOrder + 1,
                    PortraitCenterX, footY, PortraitHeight);

                // Terkunci = siluet gelap; terbuka = warna asli.
                portraitRenderer.color = portraitLocked ? LockedSilhouetteColor : Color.white;
            }
        }

        if (portraitLockRenderer != null)
        {
            if (!selectionScreen || !portraitLocked || lockBadgeSprite == null)
            {
                portraitLockRenderer.enabled = false;
            }
            else
            {
                PlaceSprite(portraitLockRenderer, lockBadgeSprite, sortingOrder + 3,
                    PortraitCenterX, PortraitCenterY + 2 + bob, LockBadgePixelHeight);
                portraitLockRenderer.color = Color.white;
            }
        }

        if (characterIcons != null)
        {
            for (int i = 0; i < characterIcons.Length; i++)
            {
                bool locked = i < characterUnlocked.Length && !characterUnlocked[i];
                Sprite icon = characterScreen ? PortraitSpriteFor(i) : null;
                bool show = icon != null;

                if (!show)
                {
                    characterIcons[i].enabled = false;
                }
                else
                {
                    PlaceSprite(characterIcons[i], icon, sortingOrder + 2,
                        CircleX(i), CircleCenterY, IconHeight);
                    characterIcons[i].color = locked ? LockedIconTint : Color.white;
                }

                if (characterLockIcons != null && i < characterLockIcons.Length)
                {
                    if (!show || !locked || miniLockSprite == null)
                    {
                        characterLockIcons[i].enabled = false;
                    }
                    else
                    {
                        PlaceSprite(characterLockIcons[i], miniLockSprite, sortingOrder + 3,
                            CircleX(i) + 5, CircleCenterY - 5, MiniLockPixelHeight);
                        characterLockIcons[i].color = Color.white;
                    }
                }
            }
        }

        // Senjata tidak digambar di menu lagi (layout 20 Minutes Till Dawn):
        // pilihan hanya kotak teks dan preview besar sudah dihapus. Senjata
        // hanya terlihat saat gameplay.

        if (!selectionScreen && portraitRenderer != null) portraitRenderer.enabled = false;
    }

    /// <summary>
    /// Sprite potret per karakter (frame pertama / idle_down_0). Valentine
    /// (indeks 1), Rose (indeks 2), dan Scarlett (indeks 3) memakai art
    /// masing-masing; selain itu Jake.
    /// </summary>
    private Sprite PortraitSpriteFor(int characterIdx)
    {
        Sprite[] frames = IdleFramesFor(characterIdx);
        return frames != null && frames.Length > 0 ? frames[0] : null;
    }

    private bool CharacterSpriteAvailable(int characterIdx)
    {
        Sprite[] frames = IdleFramesFor(characterIdx);
        return frames != null && frames.Length > 0;
    }

    /// <summary>
    /// Daftar frame idle (idle_down_0..7) untuk animasi potret menu.
    /// Valentine/Rose/Scarlett dimuat dari folder Resources masing-masing;
    /// Jake memakai array jakeIdleFrames yang diisi Setup Main Menu (karena
    /// sheet Jake ada di luar Resources). Kalau frame tidak lengkap, potret
    /// turun ke frame statis.
    /// </summary>
    private Sprite[] IdleFramesFor(int characterIdx)
    {
        if (characterIdx < 0 || characterIdx >= CharacterNames.Length) return null;

        if (characterIdleFrames == null)
        {
            characterIdleFrames = new Sprite[CharacterNames.Length][];
            characterIdleFramesTried = new bool[CharacterNames.Length];
        }

        if (characterIdleFramesTried[characterIdx]) return characterIdleFrames[characterIdx];
        characterIdleFramesTried[characterIdx] = true;

        Sprite[] frames;
        if (characterIdx == WaveBreakerBootstrap.ValentineIndex)
        {
            frames = LoadIdleFramesFromResources("Valentine", "valentine_idle_down_");
            if (frames == null) frames = SinglePortrait(valentinePortrait);
        }
        else if (characterIdx == WaveBreakerBootstrap.RoseIndex)
        {
            frames = LoadIdleFramesFromResources("Rose", "rose_idle_down_");
            if (frames == null) frames = SinglePortrait(ResolveRosePortrait());
        }
        else if (characterIdx == WaveBreakerBootstrap.ScarlettIndex)
        {
            frames = LoadIdleFramesFromResources("Scarlett", "scarlett_idle_down_");
            if (frames == null) frames = SinglePortrait(ResolveScarlettPortrait());
        }
        else
        {
            frames = CompactFrames(jakeIdleFrames);
            if (frames == null) frames = SinglePortrait(jakePortrait);
        }

        characterIdleFrames[characterIdx] = frames;
        return frames;
    }

    private static Sprite[] LoadIdleFramesFromResources(string folder, string prefix)
    {
        return CollectIdleFrames(Resources.LoadAll<Sprite>(folder), prefix);
    }

    private static Sprite[] CollectIdleFrames(Sprite[] sprites, string prefix)
    {
        if (sprites == null || sprites.Length == 0) return null;

        var ordered = new Sprite[MenuIdleFrameCount];
        int found = 0;

        for (int i = 0; i < MenuIdleFrameCount; i++)
        {
            string wanted = prefix + i;
            for (int s = 0; s < sprites.Length; s++)
            {
                Sprite sprite = sprites[s];
                if (sprite != null && sprite.name == wanted)
                {
                    ordered[i] = sprite;
                    found++;
                    break;
                }
            }
        }

        return found > 0 ? CompactFrames(ordered) : null;
    }

    private static Sprite[] CompactFrames(Sprite[] frames)
    {
        if (frames == null || frames.Length == 0) return null;

        int count = 0;
        for (int i = 0; i < frames.Length; i++)
            if (frames[i] != null) count++;

        if (count == 0) return null;
        if (count == frames.Length) return frames;

        var compact = new Sprite[count];
        int cursor = 0;
        for (int i = 0; i < frames.Length; i++)
            if (frames[i] != null) compact[cursor++] = frames[i];

        return compact;
    }

    private static Sprite[] SinglePortrait(Sprite sprite)
    {
        return sprite != null ? new[] { sprite } : null;
    }

    /// <summary>
    /// Potret Rose: pakai field scene kalau sudah diisi Setup Main Menu;
    /// kalau belum, muat sprite idle dari Resources/Rose (lalu
    /// Resources/Menu/rose_title sebagai cadangan).
    /// </summary>
    private Sprite ResolveRosePortrait()
    {
        if (rosePortrait != null) return rosePortrait;
        if (roseFallbackTried) return roseFallback;

        roseFallbackTried = true;

        Sprite[] sprites = Resources.LoadAll<Sprite>("Rose");
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite != null && sprite.name == "rose_idle_down_0")
            {
                roseFallback = sprite;
                break;
            }
        }

        if (roseFallback == null)
            roseFallback = Resources.Load<Sprite>("Menu/rose_title");

        return roseFallback;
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
    /// Menaruh frame animasi potret dengan skala tetap mengacu ke frame
    /// referensi (frame 0) dan kaki selalu menempel di footY. Rect tiap frame
    /// bisa berbeda 1-2 px karena tight slice, jadi tanpa acuan tetap karakter
    /// terlihat bergetar ukurannya.
    /// </summary>
    private void PlaceSpriteAnchored(SpriteRenderer renderer, Sprite sprite, Sprite reference,
        int order, int centerX, int footY, int pixelHeight)
    {
        if (renderer == null || sprite == null || reference == null) return;

        float referenceHeight = reference.bounds.size.y;
        if (referenceHeight <= 0.0001f)
        {
            renderer.enabled = false;
            return;
        }

        float scale = (pixelHeight / pixelsPerUnit) / referenceHeight;
        Vector3 center = SurfaceToLocal(centerX, footY)
            + Vector3.up * (sprite.bounds.size.y * scale * 0.5f);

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
    /// Sprite senjata asli (side) untuk indeks 0 pistol, 1 shotgun, 2 rifle, 3 sniper.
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

        string[] sideNames = { "pistol_side", "shotgun_side", "rifle_side", "sniper_side" };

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
        int width = PixelFont.Measure(TitleLabels[index], 2) + 40;
        return new RectInt(PanelWidth / 2 - width / 2, y - 4, width, 18);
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

    /// <summary>
    /// Rect kotak pilihan senjata ke-i di layar Pilih Senjata. Lebar berasal
    /// dari jumlah senjata dalam zona kiri selebar WeaponCardsTotalWidth
    /// (berhenti sebelum potret karakter), jadi kotak otomatis menyempit
    /// kalau kelak ada senjata ke-5 dst.
    /// </summary>
    private static RectInt WeaponCardRect(int index)
    {
        int count = Mathf.Max(1, WeaponNames.Length);
        int width = (WeaponCardsTotalWidth - (count - 1) * WeaponCardGap) / count;
        int x = NavButtonMargin + index * (width + WeaponCardGap);
        return new RectInt(x, WeaponCardBottomY, width, WeaponCardHeight);
    }

    /// <summary>
    /// Rect kartu gambar arena ke-i. Lebar berasal dari jumlah arena, jadi
    /// kartu otomatis menyempit kalau kelak ada Arena 3 dst.
    /// </summary>
    private static RectInt ArenaCardRect(int index)
    {
        int count = Mathf.Max(1, ArenaCatalog.Count);
        int totalWidth = PanelWidth - NavButtonMargin * 2;
        int width = (totalWidth - (count - 1) * ArenaCardGap) / count;
        int x = NavButtonMargin + index * (width + ArenaCardGap);
        return new RectInt(x, ArenaCardBottomY, width, ArenaCardHeight);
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

        GameAudio.Play("ui_page");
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
