using UnityEngine;

/// <summary>
/// Getar kamera singkat: offset acak yang meredup sampai nol.
/// Dipasang di kamera gameplay oleh WaveBreakerBootstrap; dipakai
/// misalnya saat hentak bumi Lemgo menghantam tanah.
///
/// Offset diterapkan di LateUpdate dan dikembalikan (dikurangi) di awal
/// LateUpdate berikutnya, supaya tidak menggeser posisi kamera permanen
/// walau kamera induknya (ArenaCamera) juga mengatur posisi tiap frame.
/// </summary>
public class CameraShake : MonoBehaviour
{
    private float strength;
    private float duration;
    private float remaining;
    private Vector3 lastOffset;

    /// <summary>Instance aktif, atau kamera utama yang punya komponen ini.</summary>
    public static CameraShake Instance
    {
        get
        {
            if (activeInstance != null) return activeInstance;

            var cam = Camera.main;
            if (cam != null) activeInstance = cam.GetComponent<CameraShake>();

            return activeInstance;
        }
    }

    private static CameraShake activeInstance;

    /// <summary>Menggetarkan kamera utama (kalau komponennya sudah terpasang).</summary>
    public static void Shake(float shakeStrength, float shakeDuration)
    {
        var instance = Instance;
        if (instance == null) return;

        instance.strength = Mathf.Max(0f, shakeStrength);
        instance.duration = Mathf.Max(0.01f, shakeDuration);
        instance.remaining = instance.duration;
    }

    private void Awake()
    {
        activeInstance = this;
    }

    private void OnDestroy()
    {
        if (activeInstance == this) activeInstance = null;
        transform.position -= lastOffset;
        lastOffset = Vector3.zero;
    }

    private void OnDisable()
    {
        transform.position -= lastOffset;
        lastOffset = Vector3.zero;
        remaining = 0f;
    }

    private void LateUpdate()
    {
        // Kembalikan offset frame sebelumnya sebelum menghitung yang baru,
        // supaya posisi dasar kamera (diatur ArenaCamera) tidak bergeser.
        transform.position -= lastOffset;
        lastOffset = Vector3.zero;

        if (remaining <= 0f || strength <= 0f) return;

        remaining -= Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(remaining / duration);

        lastOffset = new Vector3(
            Random.Range(-1f, 1f),
            Random.Range(-1f, 1f),
            0f) * (strength * t);

        transform.position += lastOffset;
    }
}
