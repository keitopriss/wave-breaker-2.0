using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mengganti sprite karakter dengan art Valentine (rambut perak, aura arwah)
/// tanpa mengubah Animator/clip Jake. Setiap frame, sprite yang sedang
/// ditampilkan Animator (mis. "idle_down_3") dipetakan ke sprite Valentine
/// dengan nama yang sama ("valentine_idle_down_3") dari folder Resources.
/// Kalau sprite Valentine tidak ditemukan, sprite asli tetap dipakai.
/// Komponen ini hanya dipasang ke player kalau Valentine dipilih di menu.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class ValentineSkin : MonoBehaviour
{
    private const string ResourcesFolder = "Valentine";
    private const string SpritePrefix = "valentine_";

    private static readonly Dictionary<string, Sprite> SpritesByKey =
        new Dictionary<string, Sprite>();

    private SpriteRenderer spriteRenderer;
    private bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Domain reload bisa dimatikan; asset Resources tetap boleh dipakai
        // ulang, tapi cache harus dibangun ulang di sesi Play baru.
        SpritesByKey.Clear();
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        LoadSprites();
    }

    private void LoadSprites()
    {
        if (loaded) return;
        loaded = true;

        Sprite[] sprites = Resources.LoadAll<Sprite>(ResourcesFolder);
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite == null) continue;

            string name = sprite.name;
            string key = name.StartsWith(SpritePrefix)
                ? name.Substring(SpritePrefix.Length)
                : name;

            if (!SpritesByKey.ContainsKey(key))
                SpritesByKey[key] = sprite;
        }
    }

    private void LateUpdate()
    {
        if (!loaded) LoadSprites();
        if (spriteRenderer == null || SpritesByKey.Count == 0) return;

        Sprite current = spriteRenderer.sprite;
        if (current == null) return;

        // Sprite Valentine yang sudah terpasang dibiarkan.
        if (current.name.StartsWith(SpritePrefix)) return;

        if (SpritesByKey.TryGetValue(current.name, out Sprite valentine))
            spriteRenderer.sprite = valentine;
    }
}
