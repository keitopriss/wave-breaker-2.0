using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Layar level up gaya 20 Minutes Till Dawn: pause game, tampilkan 3 kartu
/// upgrade, pilih dengan klik atau tombol 1/2/3.
/// </summary>
public class LevelUpUI : MonoBehaviour
{
    public static LevelUpUI Instance { get; private set; }

    /// <summary>Waktu unscaled saat layar terakhir ditutup (untuk mencegah tembakan tak sengaja).</summary>
    public static float LastClosedUnscaledTime { get; private set; }

    public bool IsOpen => isOpen;

    /// <summary>
    /// Reset state statis tiap masuk Play. Domain Reload bisa dimatikan
    /// (Enter Play Mode Options), jadi timestamp sesi lama harus dibuang.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        LastClosedUnscaledTime = float.NegativeInfinity;
    }

    [Header("Kartu")]
    [SerializeField] private int cardWidth = 120;
    [SerializeField] private int cardHeight = 76;
    [SerializeField, Min(1f)] private float pixelsPerUnit = 26f;
    [SerializeField, Min(1f)] private float cardPitch = 5.2f;
    [SerializeField] private int sortingOrder = 200;

    private sealed class Card
    {
        public GameObject Go;
        public SpriteRenderer Renderer;
        public Texture2D Texture;
        public Sprite Sprite;
        public UpgradeOption Option;
        public float Scale = 1f;
    }

    private static Sprite whiteSprite;

    private Camera cam;
    private GameObject content;
    private SpriteRenderer overlay;
    private SpriteRenderer titleRenderer;
    private SpriteRenderer subtitleRenderer;
    private Texture2D titleTexture;
    private Texture2D subtitleTexture;
    private Sprite titleSprite;
    private Sprite subtitleSprite;

    private Card[] cards;
    private UpgradeOption[] currentOptions;
    private Action<UpgradeOption> onChosen;
    private bool isOpen;
    private int hoveredIndex = -1;

    private void Awake()
    {
        Instance = this;

        cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        BuildContent();
        content.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (titleTexture != null) Destroy(titleTexture);
        if (subtitleTexture != null) Destroy(subtitleTexture);
        if (titleSprite != null) Destroy(titleSprite);
        if (subtitleSprite != null) Destroy(subtitleSprite);

        if (cards == null) return;

        foreach (var card in cards)
        {
            if (card == null) continue;
            if (card.Sprite != null) Destroy(card.Sprite);
            if (card.Texture != null) Destroy(card.Texture);
        }
    }

    private void BuildContent()
    {
        content = new GameObject("Content");
        content.transform.SetParent(transform, false);

        overlay = CreateRenderer("Overlay", sortingOrder - 10, content.transform);
        overlay.sprite = GetWhiteSprite();
        overlay.color = new Color(0f, 0f, 0f, 0.68f);

        titleRenderer = CreateRenderer("Title", sortingOrder + 5, content.transform);
        subtitleRenderer = CreateRenderer("Subtitle", sortingOrder + 6, content.transform);

        DrawStaticText(ref titleTexture, ref titleSprite, titleRenderer, "LEVEL UP", 3, PixelPalette.Gold);
        DrawStaticText(ref subtitleTexture, ref subtitleSprite, subtitleRenderer, "PILIH 1 KARTU", 2, PixelPalette.Text);

        cards = new Card[3];
        for (int i = 0; i < cards.Length; i++)
        {
            var go = new GameObject("Card_" + i);
            go.transform.SetParent(content.transform, false);
            go.transform.localPosition = new Vector3((i - 1) * cardPitch, 0f, 1.6f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder + i;

            cards[i] = new Card { Go = go, Renderer = renderer };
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

    private void DrawStaticText(ref Texture2D texture, ref Sprite sprite, SpriteRenderer renderer, string text, int scale, Color32 color)
    {
        int width = PixelFont.Measure(text, scale) + scale * 2;
        int height = PixelFont.MeasureHeight(scale) + scale * 2;

        var surface = new PixelSurface(width, height);
        surface.Clear(PixelPalette.Clear);
        PixelFont.DrawShadowed(surface, text, scale, scale, color, PixelPalette.TextShadow, scale);

        texture = surface.ToTexture("LevelUpText");
        sprite = PixelSurface.ToSprite(texture, pixelsPerUnit, "LevelUpText");
        renderer.sprite = sprite;
    }

    public void Show(UpgradeOption[] options, Action<UpgradeOption> chosen)
    {
        if (GameOverUI.IsOpen) return;
        if (options == null || options.Length == 0) return;

        // Menu buff tidak boleh menutupi layar level up.
        if (BuffMenuUI.Instance != null) BuffMenuUI.Instance.ForceClose();

        // Menu jeda juga harus menyingkir.
        if (PauseMenuUI.Instance != null) PauseMenuUI.Instance.ForceClose();

        currentOptions = options;
        onChosen = chosen;
        isOpen = true;
        hoveredIndex = -1;

        Time.timeScale = 0f;
        content.SetActive(true);

        UpdateOverlaySize();

        float cardTop = cardHeight / pixelsPerUnit * 0.5f;
        titleRenderer.transform.localPosition = new Vector3(0f, cardTop + 1.02f, 1.6f);
        subtitleRenderer.transform.localPosition = new Vector3(0f, cardTop + 0.42f, 1.6f);

        for (int i = 0; i < cards.Length; i++)
        {
            bool hasCard = i < options.Length;
            cards[i].Go.SetActive(hasCard);
            cards[i].Option = hasCard ? options[i] : null;
            cards[i].Scale = 1f;
            cards[i].Go.transform.localScale = Vector3.one;

            if (!hasCard) continue;

            DrawCard(cards[i], false);
        }

        UpdateHover(true);
    }

    private void Update()
    {
        if (!isOpen) return;

        // Game Over / player mati selalu menang; jangan pilih kartu lagi.
        if (GameOverUI.IsOpen) return;
        if (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead) return;

        UpdateHover(false);
        HandleSelection();
        AnimateCards();
    }

    private void UpdateOverlaySize()
    {
        if (cam == null || overlay == null) return;

        float height = cam.orthographicSize * 2f;
        float width = height * cam.aspect;

        overlay.transform.localPosition = new Vector3(0f, 0f, 0.4f);
        overlay.transform.localScale = new Vector3(width, height, 1f);
    }

    private void UpdateHover(bool force)
    {
        if (cam == null || cards == null) return;

        var mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 screen = mouse.position.ReadValue();
        float depth = Mathf.Abs(cam.transform.position.z);
        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));

        int found = -1;

        for (int i = 0; i < cards.Length; i++)
        {
            if (!cards[i].Go.activeSelf || cards[i].Option == null) continue;

            Vector3 pos = cards[i].Go.transform.position;
            var bounds = new Rect(
                pos.x - cardWidth / pixelsPerUnit * 0.5f,
                pos.y - cardHeight / pixelsPerUnit * 0.5f,
                cardWidth / pixelsPerUnit,
                cardHeight / pixelsPerUnit);

            if (bounds.Contains(new Vector2(world.x, world.y)))
            {
                found = i;
                break;
            }
        }

        if (force || found != hoveredIndex)
        {
            int previous = hoveredIndex;
            hoveredIndex = found;

            if (found >= 0 && found != previous) GameAudio.Play("ui_tick");

            if (previous >= 0 && previous < cards.Length && cards[previous].Option != null)
                DrawCard(cards[previous], false);

            if (hoveredIndex >= 0 && cards[hoveredIndex].Option != null)
                DrawCard(cards[hoveredIndex], true);
        }
    }

    private void HandleSelection()
    {
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && hoveredIndex >= 0)
        {
            Choose(hoveredIndex);
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) Choose(0);
        else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) Choose(1);
        else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) Choose(2);
    }

    private void Choose(int index)
    {
        if (!isOpen || currentOptions == null || index < 0 || index >= currentOptions.Length) return;

        var option = currentOptions[index];
        var callback = onChosen;

        onChosen = null;
        isOpen = false;

        if (callback != null) callback(option);

        // Kalau callback tidak membuka layar baru (level berikutnya), tutup dan lanjutkan game.
        if (!isOpen) Close();
    }

    private void Close()
    {
        isOpen = false;
        hoveredIndex = -1;
        currentOptions = null;
        onChosen = null;

        Time.timeScale = 1f;
        LastClosedUnscaledTime = Time.unscaledTime;
        if (content != null) content.SetActive(false);
    }

    /// <summary>
    /// Sembunyikan layar tanpa memilih kartu dan tanpa mengubah timeScale.
    /// Dipakai saat Game Over muncul di tengah layar level up.
    /// </summary>
    public void ForceClose()
    {
        if (!isOpen) return;

        isOpen = false;
        hoveredIndex = -1;
        currentOptions = null;
        onChosen = null;

        if (content != null) content.SetActive(false);
    }

    private void AnimateCards()
    {
        if (cards == null) return;

        float dt = Time.unscaledDeltaTime * 8f;

        for (int i = 0; i < cards.Length; i++)
        {
            var card = cards[i];
            if (!card.Go.activeSelf) continue;

            float target = i == hoveredIndex ? 1.045f : 1f;
            card.Scale = Mathf.MoveTowards(card.Scale, target, dt);
            card.Go.transform.localScale = Vector3.one * card.Scale;
        }
    }

    private void DrawCard(Card card, bool hovered)
    {
        if (card == null || card.Option == null) return;

        var surface = new PixelSurface(cardWidth, cardHeight);
        surface.Clear(PixelPalette.Clear);

        Color32 fill = hovered ? PixelPalette.PanelLight : PixelPalette.Panel;
        Color32 border = hovered ? PixelPalette.BorderBright : PixelPalette.Border;

        surface.Panel(cardWidth, cardHeight, fill, border);
        surface.Frame(3, 3, cardWidth - 6, cardHeight - 6, new Color32(70, 56, 40, 130));

        PixelIcons.Draw(surface, card.Option.Icon, cardWidth / 2, 55, 2);
        PixelFont.DrawCentered(surface, card.Option.Name, cardWidth / 2, 30, PixelPalette.Text, 2, true);
        PixelFont.DrawCentered(surface, card.Option.Effect, cardWidth / 2, 12, PixelPalette.Gold, 2, true);

        if (card.Texture == null)
        {
            card.Texture = surface.ToTexture("LevelUpCard");
            card.Sprite = PixelSurface.ToSprite(card.Texture, pixelsPerUnit, "LevelUpCard");
            card.Renderer.sprite = card.Sprite;
        }
        else
        {
            card.Texture.SetPixels32(surface.Pixels);
            card.Texture.Apply(false, false);
        }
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
