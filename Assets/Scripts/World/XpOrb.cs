using UnityEngine;

/// <summary>
/// Orb XP yang jatuh dari musuh/dummy. Melayang, lalu tertarik ke player
/// saat masuk radius pickup dan diserap untuk menambah XP.
/// </summary>
public class XpOrb : MonoBehaviour
{
    private static Sprite sharedSprite;

    [SerializeField, Min(1)] private int value = 1;
    [SerializeField, Min(0f)] private float bobAmplitude = 0.06f;
    [SerializeField, Min(0f)] private float bobSpeed = 3f;
    [SerializeField, Min(0f)] private float collectDistance = 0.32f;

    private SpriteRenderer orbRenderer;
    private float phase;
    private float baseY;

    public static XpOrb Spawn(Vector3 position, int amount = 1)
    {
        var go = new GameObject("XpOrb");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * 1.1f;

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = GetSharedSprite();
        renderer.sortingOrder = 6;

        var orb = go.AddComponent<XpOrb>();
        orb.value = Mathf.Max(1, amount);
        return orb;
    }

    private void Awake()
    {
        orbRenderer = GetComponent<SpriteRenderer>();
        if (orbRenderer == null) orbRenderer = gameObject.AddComponent<SpriteRenderer>();
        if (orbRenderer.sprite == null) orbRenderer.sprite = GetSharedSprite();
        orbRenderer.sortingOrder = 6;

        phase = Random.value * 6.2831853f;
        baseY = transform.position.y;
    }

    private void Update()
    {
        var level = PlayerLevel.Instance;
        if (level == null) return;

        Vector3 pos = transform.position;
        Vector3 to = level.transform.position - pos;
        float distance = to.magnitude;
        float radius = Mathf.Max(0.5f, level.PickupRadius);

        if (distance <= radius)
        {
            float pull = 1f - Mathf.Clamp01(distance / radius);
            float speed = Mathf.Lerp(3f, 16f, pull);
            pos += to.normalized * (speed * Time.deltaTime);
            transform.position = pos;

            // Sedikit membesar saat mendekat.
            transform.localScale = Vector3.one * Mathf.Lerp(1.1f, 1.4f, pull);
        }
        else
        {
            pos.y = baseY + Mathf.Sin(Time.time * bobSpeed + phase) * bobAmplitude;
            transform.position = pos;
        }

        if (distance < collectDistance)
        {
            GameAudio.Play("xp_pickup");

            level.AddXp(value);
            Destroy(gameObject);
        }
    }

    private static Sprite GetSharedSprite()
    {
        if (sharedSprite != null) return sharedSprite;

        var surface = new PixelSurface(7, 7);
        surface.Clear(PixelPalette.Clear);

        Color32 border = new Color32(34, 118, 108, 255);
        Color32 fill = new Color32(120, 240, 215, 255);
        Color32 highlight = new Color32(232, 255, 250, 255);

        for (int y = 0; y < 7; y++)
        {
            for (int x = 0; x < 7; x++)
            {
                int distance = Mathf.Abs(x - 3) + Mathf.Abs(y - 3);

                if (distance <= 2) surface.Px(x, y, fill);
                else if (distance == 3) surface.Px(x, y, border);
            }
        }

        // Kilau kecil di sisi kiri atas.
        surface.Px(2, 4, highlight);
        surface.Px(3, 5, highlight);

        var texture = surface.ToTexture("XpOrbTexture");
        sharedSprite = PixelSurface.ToSprite(texture, 16f, "XpOrbSprite");
        return sharedSprite;
    }
}
