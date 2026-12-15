using UnityEngine;

/// <summary>
/// HUD layar: garis merah HP di kiri atas, XP bar tipis di tengah atas,
/// teks level, dan teks fase di bawah XP bar.
/// Semua digambar procedural (tanpa aset).
/// </summary>
public class ScreenHud : MonoBehaviour
{
    public static ScreenHud Instance { get; private set; }

    /// <summary>
    /// Posisi acuan HUD dalam koordinat lokal kamera (titik 0 = tengah layar).
    /// Dipakai juga oleh AmmoHud supaya semua elemen kiri atas sejajar.
    /// </summary>
    public struct HudLayout
    {
        public float LeftEdge;     // x tepi kiri HP bar
        public float HpCenterY;    // y tengah HP bar
        public float HpHeight;     // tinggi HP bar (unit dunia)
        public float HpBarWidth;   // lebar HP bar (unit dunia)
        public float PixelsPerUnit;
        public float Margin;
        public int SortingOrder;
    }

    public const float DefaultMargin = 0.4f;
    public const float DefaultPixelsPerUnit = 20f;

    // Jarak baris HP dari tepi atas layar (unit dunia, sebelum margin).
    private const float HpTopOffset = 0.82f;

    [Header("Tata Letak")]
    [SerializeField, Min(0f)] private float margin = DefaultMargin;
    [SerializeField, Min(1f)] private float pixelsPerUnit = DefaultPixelsPerUnit;
    [SerializeField] private int sortingOrder = 100;

    private const int HpWidth = 150;
    private const int HpHeight = 9;
    private const int XpWidth = 260;
    private const int XpHeight = 5;
    private const int PhaseTextScale = 2;

    // Jarak teks fase dari tepi atas layar (unit dunia).
    private const float PhaseTopOffset = 0.78f;
    private const float PhaseTimerTopOffset = 1.55f;
    private const float PhasePulseAmount = 0.15f;
    private const float PhaseFlashTime = 0.3f;

    // Keycap Esc permanen di pojok kanan bawah (hint tombol jeda di luar pause).
    private const int EscKeycapWidth = 34;
    private const int EscKeycapHeight = 16;
    private const int EscHintGap = 6;
    private const float EscHintAlpha = 0.8f;

    // Ikon Esc memudar saat player bergerak atau menembak, muncul saat diam.
    private const float EscHintFadeSpeed = 3.2f;   // alpha per detik
    private const float EscHintMoveThreshold = 0.04f; // kecepatan kuadrat minimum


    private static readonly Color32 TimerPausedColor = new Color32(150, 130, 110, 255);

    /// <summary>
    /// Layout HUD kiri atas. Tetap mengembalikan nilai wajar walau ScreenHud
    /// belum ada di scene (mis. saat Play baru dimulai).
    /// </summary>
    public static HudLayout GetLayout(Camera cam)
    {
        var hud = Instance;

        float marginValue = hud != null ? hud.margin : DefaultMargin;
        float ppu = hud != null ? hud.pixelsPerUnit : DefaultPixelsPerUnit;
        if (cam == null && hud != null) cam = hud.cam;
        if (cam == null) cam = Camera.main;

        float ortho = cam != null ? cam.orthographicSize : 6f;
        float aspect = cam != null && cam.aspect > 0f ? cam.aspect : 16f / 9f;
        float halfWidth = ortho * aspect;

        return new HudLayout
        {
            LeftEdge = -halfWidth + marginValue,
            HpCenterY = ortho - marginValue - HpTopOffset,
            HpHeight = HpHeight / Mathf.Max(1f, ppu),
            HpBarWidth = HpWidth / Mathf.Max(1f, ppu),
            PixelsPerUnit = ppu,
            Margin = marginValue,
            SortingOrder = hud != null ? hud.sortingOrder : 100
        };
    }

    private Camera cam;
    private PlayerHealth health;
    private PlayerLevel level;
    private Rigidbody2D playerBody;
    private WeaponController weapon;

    private SpriteRenderer hpRenderer;
    private SpriteRenderer xpRenderer;
    private SpriteRenderer levelRenderer;
    private SpriteRenderer phaseRenderer;
    private SpriteRenderer phaseTimerRenderer;
    private SpriteRenderer escHintRenderer;

    private Texture2D hpTexture;
    private Texture2D xpTexture;
    private Texture2D levelTexture;
    private Texture2D phaseTexture;
    private Texture2D phaseTimerTexture;
    private Texture2D escHintTexture;
    private Sprite hpSprite;
    private Sprite xpSprite;
    private Sprite levelSprite;
    private Sprite phaseSprite;
    private Sprite phaseTimerSprite;
    private Sprite escHintSprite;

    private float lastHp = -1f;
    private float lastXp = -1f;
    private int lastLevel = -1;
    private int lastPhase = -1;
    private int lastTimerSeconds = -1;
    private bool lastTimerPaused;
    private float flashTimer;
    private float phaseFlashTimer;
    private int levelTextWidth = 1;
    private int escHintWidth = 1;
    private int escHintHeight = 1;
    private float escHintCurrentAlpha = EscHintAlpha;

    private void Awake()
    {
        Instance = this;

        cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        hpRenderer = CreateRenderer("HpBar", sortingOrder);
        xpRenderer = CreateRenderer("XpBar", sortingOrder + 1);
        levelRenderer = CreateRenderer("LevelText", sortingOrder + 2);
        phaseRenderer = CreateRenderer("PhaseText", sortingOrder + 3);
        phaseTimerRenderer = CreateRenderer("PhaseTimerText", sortingOrder + 4);
        escHintRenderer = CreateRenderer("EscHint", sortingOrder + 5);
        DrawEscHint();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (hpTexture != null) Destroy(hpTexture);
        if (xpTexture != null) Destroy(xpTexture);
        if (levelTexture != null) Destroy(levelTexture);
        if (phaseTexture != null) Destroy(phaseTexture);
        if (phaseTimerTexture != null) Destroy(phaseTimerTexture);
        if (escHintTexture != null) Destroy(escHintTexture);
        if (hpSprite != null) Destroy(hpSprite);
        if (xpSprite != null) Destroy(xpSprite);
        if (levelSprite != null) Destroy(levelSprite);
        if (phaseSprite != null) Destroy(phaseSprite);
        if (phaseTimerSprite != null) Destroy(phaseTimerSprite);
        if (escHintSprite != null) Destroy(escHintSprite);
    }

    private SpriteRenderer CreateRenderer(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = order;
        return renderer;
    }

    private void LateUpdate()
    {
        if (cam == null) return;

        if (health == null) health = PlayerHealth.Instance;
        if (level == null) level = PlayerLevel.Instance;

        if (playerBody == null && health != null)
            playerBody = health.GetComponent<Rigidbody2D>();

        if (weapon == null)
            weapon = Object.FindAnyObjectByType<WeaponController>();

        float ortho = cam.orthographicSize;
        float halfWidth = ortho * cam.aspect;
        float top = ortho - margin;

        float hpWidth = HpWidth / pixelsPerUnit;
        float xpWidth = XpWidth / pixelsPerUnit;
        float levelWidth = levelTextWidth / pixelsPerUnit;

        if (health != null)
        {
            float value = health.Normalized;

            if (lastHp >= 0f && value < lastHp - 0.0001f)
                flashTimer = 0.12f;

            bool changed = !Mathf.Approximately(value, lastHp);
            bool flashing = flashTimer > 0f;

            if (changed || flashing)
            {
                DrawHealth(value);
                lastHp = value;
            }

            if (flashing)
            {
                flashTimer = Mathf.Max(0f, flashTimer - Time.unscaledDeltaTime);
                if (flashTimer <= 0f) DrawHealth(value);
            }
        }

        if (level != null)
        {
            if (!Mathf.Approximately(level.XpNormalized, lastXp) || level.Level != lastLevel)
            {
                DrawXp(level.XpNormalized);
                DrawLevelText(level.Level);
                lastXp = level.XpNormalized;
                lastLevel = level.Level;
                levelTextWidth = Mathf.Max(1, PixelFont.Measure("LV " + level.Level, 2) + 4);
                levelWidth = levelTextWidth / pixelsPerUnit;
            }
        }

        var progress = RunProgress.Instance;
        if (progress != null)
        {
            if (progress.Phase != lastPhase)
            {
                bool advanced = lastPhase > 0 && progress.Phase > lastPhase;
                lastPhase = progress.Phase;

                if (advanced) phaseFlashTimer = PhaseFlashTime;

                DrawPhaseText(progress.Phase, progress.MaxPhase, phaseFlashTimer > 0f);
            }

            if (phaseFlashTimer > 0f)
            {
                phaseFlashTimer = Mathf.Max(0f, phaseFlashTimer - Time.unscaledDeltaTime);
                if (phaseFlashTimer <= 0f)
                    DrawPhaseText(progress.Phase, progress.MaxPhase, false);
            }

            int seconds = Mathf.CeilToInt(progress.RemainingTime - 0.0001f);
            bool timerPaused = progress.IsTimerPaused;

            if (seconds != lastTimerSeconds || timerPaused != lastTimerPaused)
            {
                lastTimerSeconds = seconds;
                lastTimerPaused = timerPaused;
                DrawPhaseTimer(seconds, timerPaused);
            }
        }

        if (hpRenderer != null)
            hpRenderer.transform.localPosition = new Vector3(-halfWidth + margin + hpWidth * 0.5f, top - HpTopOffset, 1f);

        if (xpRenderer != null)
            xpRenderer.transform.localPosition = new Vector3(0f, top - 0.13f, 1f);

        if (levelRenderer != null)
            levelRenderer.transform.localPosition = new Vector3(-xpWidth * 0.5f - 0.22f - levelWidth * 0.5f, top - 0.13f, 1f);

        if (phaseRenderer != null)
        {
            phaseRenderer.transform.localPosition = new Vector3(0f, top - PhaseTopOffset, 1f);

            float pulse = 1f;
            if (phaseFlashTimer > 0f)
            {
                float t = phaseFlashTimer / PhaseFlashTime;
                pulse += PhasePulseAmount * Mathf.Sin(t * Mathf.PI);
            }

            phaseRenderer.transform.localScale = new Vector3(pulse, pulse, 1f);
        }

        if (phaseTimerRenderer != null)
            phaseTimerRenderer.transform.localPosition = new Vector3(0f, top - PhaseTimerTopOffset, 1f);

        if (escHintRenderer != null)
        {
            float hintWidth = escHintWidth / pixelsPerUnit;
            float hintHeight = escHintHeight / pixelsPerUnit;
            escHintRenderer.transform.localPosition = new Vector3(
                halfWidth - margin - hintWidth * 0.5f,
                -ortho + margin + hintHeight * 0.5f,
                1f);

            // Hilang saat bergerak / menembak, muncul saat diam tanpa tembak.
            bool moving = playerBody != null &&
                playerBody.linearVelocity.sqrMagnitude > EscHintMoveThreshold;
            bool shooting = weapon != null && weapon.IsTriggerHeld;
            float target = (moving || shooting) ? 0f : EscHintAlpha;

            escHintCurrentAlpha = Mathf.MoveTowards(
                escHintCurrentAlpha, target, EscHintFadeSpeed * Time.unscaledDeltaTime);

            escHintRenderer.enabled = escHintCurrentAlpha > 0.01f;

            Color color = escHintRenderer.color;
            color.a = escHintCurrentAlpha;
            escHintRenderer.color = color;
        }
    }

    private void DrawHealth(float normalized)
    {
        var surface = new PixelSurface(HpWidth, HpHeight);
        surface.Clear(PixelPalette.Clear);
        surface.Panel(HpWidth, HpHeight, PixelPalette.BarBack, new Color32(20, 16, 14, 230));

        Color32 color = normalized <= 0.25f ? PixelPalette.DarkRed
            : normalized <= 0.5f ? PixelPalette.Orange
            : PixelPalette.Red;

        if (flashTimer > 0f) color = PixelPalette.White;

        int fill = Mathf.RoundToInt((HpWidth - 2) * normalized);

        if (fill > 0)
        {
            surface.Fill(1, 1, fill, HpHeight - 2, color);
            surface.Fill(1, HpHeight - 3, fill, 1, Color32.Lerp(color, PixelPalette.White, 0.35f));
        }

        Apply(ref hpTexture, ref hpSprite, hpRenderer, surface, "HpBarTexture");
    }

    private void DrawXp(float normalized)
    {
        var surface = new PixelSurface(XpWidth, XpHeight);
        surface.Clear(PixelPalette.Clear);
        surface.Panel(XpWidth, XpHeight, PixelPalette.CyanDark, new Color32(20, 16, 14, 230));

        int fill = Mathf.RoundToInt((XpWidth - 2) * normalized);

        if (fill > 0)
        {
            surface.Fill(1, 1, fill, XpHeight - 2, PixelPalette.Cyan);
            surface.Fill(1, XpHeight - 2, fill, 1, PixelPalette.White);
        }

        Apply(ref xpTexture, ref xpSprite, xpRenderer, surface, "XpBarTexture");
    }

    private void DrawLevelText(int value)
    {
        string text = "LV " + value;
        int textWidth = PixelFont.Measure(text, 2);
        int width = Mathf.Max(1, textWidth + 4);
        int height = PixelFont.MeasureHeight(2) + 4;

        var surface = new PixelSurface(width, height);
        surface.Clear(PixelPalette.Clear);
        PixelFont.DrawShadowed(surface, text, 2, 2, PixelPalette.Text, PixelPalette.TextShadow, 2);

        Apply(ref levelTexture, ref levelSprite, levelRenderer, surface, "LevelTextTexture");
    }

    private void DrawPhaseText(int phase, int maxPhase, bool flashing)
    {
        string text = "FASE " + phase + "/" + maxPhase;
        int textWidth = PixelFont.Measure(text, PhaseTextScale);
        int width = Mathf.Max(1, textWidth + 4);
        int height = PixelFont.MeasureHeight(PhaseTextScale) + 4;

        Color32 color = flashing ? PixelPalette.White : PixelPalette.Text;

        var surface = new PixelSurface(width, height);
        surface.Clear(PixelPalette.Clear);
        PixelFont.DrawShadowed(surface, text, 2, 2, color, PixelPalette.TextShadow, PhaseTextScale);

        Apply(ref phaseTexture, ref phaseSprite, phaseRenderer, surface, "PhaseTextTexture");
    }

    private void DrawPhaseTimer(int seconds, bool paused)
    {
        int clamped = Mathf.Max(0, seconds);
        string text = (clamped / 60) + ":" + (clamped % 60).ToString("00");

        int textWidth = PixelFont.Measure(text, PhaseTextScale);
        int width = Mathf.Max(1, textWidth + 4);
        int height = PixelFont.MeasureHeight(PhaseTextScale) + 4;

        Color32 color = paused ? TimerPausedColor : PixelPalette.Gold;

        var surface = new PixelSurface(width, height);
        surface.Clear(PixelPalette.Clear);
        PixelFont.DrawShadowed(surface, text, 2, 2, color, PixelPalette.TextShadow, PhaseTextScale);

        Apply(ref phaseTimerTexture, ref phaseTimerSprite, phaseTimerRenderer, surface, "PhaseTimerTexture");
    }

    /// <summary>Keycap "ESC" + label "JEDA" permanen di pojok kanan bawah HUD.</summary>
    private void DrawEscHint()
    {
        const string label = "JEDA";
        int labelWidth = PixelFont.Measure(label, PhaseTextScale);
        int width = 2 + EscKeycapWidth + EscHintGap + labelWidth + 2;
        int height = EscKeycapHeight + 4;

        var surface = new PixelSurface(width, height);
        surface.Clear(PixelPalette.Clear);

        int keyX = 2;
        int keyY = 2;
        surface.Fill(keyX, keyY, EscKeycapWidth, EscKeycapHeight, PixelPalette.Panel);
        surface.Frame(keyX, keyY, EscKeycapWidth, EscKeycapHeight, PixelPalette.Border);

        int escWidth = PixelFont.Measure("ESC", PhaseTextScale);
        int escX = keyX + (EscKeycapWidth - escWidth) / 2;
        int escY = keyY + (EscKeycapHeight - PixelFont.MeasureHeight(PhaseTextScale)) / 2;
        PixelFont.DrawShadowed(surface, "ESC", escX, escY,
            PixelPalette.Text, PixelPalette.TextShadow, PhaseTextScale);

        PixelFont.DrawShadowed(surface, label, keyX + EscKeycapWidth + EscHintGap, escY,
            PixelPalette.Text, PixelPalette.TextShadow, PhaseTextScale);

        escHintWidth = width;
        escHintHeight = height;
        Apply(ref escHintTexture, ref escHintSprite, escHintRenderer, surface, "EscHintTexture");

        if (escHintRenderer != null)
        {
            Color color = escHintRenderer.color;
            color.a = EscHintAlpha;
            escHintRenderer.color = color;
        }
    }

    private void Apply(ref Texture2D texture, ref Sprite sprite, SpriteRenderer renderer, PixelSurface surface, string name)
    {
        if (renderer == null) return;

        if (texture == null || texture.width != surface.Width || texture.height != surface.Height)
        {
            if (sprite != null) Destroy(sprite);
            if (texture != null) Destroy(texture);

            texture = surface.ToTexture(name);
            sprite = PixelSurface.ToSprite(texture, pixelsPerUnit, name);
            renderer.sprite = sprite;
            return;
        }

        texture.SetPixels32(surface.Pixels);
        texture.Apply(false, false);
    }
}
