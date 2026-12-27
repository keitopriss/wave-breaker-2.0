using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mengganti sprite karakter dengan lembar sprite lain (mis. Scarlett)
/// tanpa mengubah Animator/clip Jake. Setiap frame, sprite yang sedang
/// ditampilkan Animator (mis. "idle_down_3") dipetakan ke sprite dengan nama
/// yang sama di folder Resources pilihan ("scarlett_idle_down_3").
/// Kalau sprite pengganti tidak ditemukan, sprite asli tetap dipakai.
/// Komponen ini hanya dipasang ke player kalau karakter tersebut dipilih.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class PlayerSkin : MonoBehaviour
{
    [SerializeField] private string resourcesFolder = "Scarlett";
    [SerializeField] private string spritePrefix = "scarlett_";

    // Cache per folder Resources, dibangun ulang tiap sesi Play baru.
    private static readonly Dictionary<string, Dictionary<string, Sprite>> CacheByFolder =
        new Dictionary<string, Dictionary<string, Sprite>>();

    private SpriteRenderer spriteRenderer;
    private Dictionary<string, Sprite> spritesByKey;
    private bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Domain reload bisa dimatikan; asset Resources tetap boleh dipakai
        // ulang, tapi cache harus dibangun ulang di sesi Play baru.
        CacheByFolder.Clear();
    }

    /// <summary>
    /// Atur sumber sprite sebelum frame pertama tampil (dipanggil bootstrap
    /// tepat setelah AddComponent, sebelum LateUpdate pertama).
    /// </summary>
    public void Configure(string folder, string prefix)
    {
        resourcesFolder = folder;
        spritePrefix = prefix;
        spritesByKey = null;
        loaded = false;
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void LateUpdate()
    {
        if (!loaded) LoadSprites();
        if (spriteRenderer == null || spritesByKey == null || spritesByKey.Count == 0) return;

        Sprite current = spriteRenderer.sprite;
        if (current == null) return;

        // Sprite pengganti yang sudah terpasang dibiarkan.
        if (!string.IsNullOrEmpty(spritePrefix) && current.name.StartsWith(spritePrefix)) return;

        if (spritesByKey.TryGetValue(current.name, out Sprite replacement))
            spriteRenderer.sprite = replacement;
    }

    private void LoadSprites()
    {
        loaded = true;

        string folder = string.IsNullOrEmpty(resourcesFolder) ? "Scarlett" : resourcesFolder;
        string prefix = spritePrefix ?? string.Empty;

        if (CacheByFolder.TryGetValue(folder, out Dictionary<string, Sprite> cache) && cache != null)
        {
            spritesByKey = cache;
            return;
        }

        cache = new Dictionary<string, Sprite>();
        Sprite[] sprites = Resources.LoadAll<Sprite>(folder);
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite == null) continue;

            string name = sprite.name;
            string key = name.StartsWith(prefix) ? name.Substring(prefix.Length) : name;

            if (!cache.ContainsKey(key)) cache[key] = sprite;
        }

        CacheByFolder[folder] = cache;
        spritesByKey = cache;
    }
}
