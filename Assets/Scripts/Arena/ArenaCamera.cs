using UnityEngine;

/// <summary>
/// Kamera arena. Punya dua mode:
/// - FitArena  : diam di tengah dan auto-fit seluruh arena.
/// - FollowPlayer : mengikuti player dengan smoothing dan berhenti (clamp)
///   di tepi arena supaya dinding tidak keluar layar.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class ArenaCamera : MonoBehaviour
{
    public enum Mode
    {
        FitArena = 0,
        FollowPlayer = 1
    }

    [SerializeField] private Mode mode = Mode.FollowPlayer;
    [SerializeField] private Vector2 arenaSize = new Vector2(50f, 28f);
    [SerializeField] private Vector2 arenaCenter = Vector2.zero;
    [SerializeField, Min(0f)] private float padding = 0.2f;

    [Header("Follow")]
    [SerializeField] private Transform followTarget;
    [SerializeField, Min(0f)] private float followSmoothTime = 0.12f;
    [SerializeField, Min(0.1f)] private float followZoom = 6f;
    [SerializeField] private bool clampToArena = true;

    private Camera cam;
    private Vector3 smoothVelocity;
    private bool initialized;

    /// <summary>
    /// Sesuaikan kamera dengan arena yang dipilih (ukuran, tengah, zoom).
    /// Clamp tetap aktif supaya kamera tidak pernah memperlihatkan luar dinding.
    /// </summary>
    public void ConfigureArena(Vector2 size, Vector2 center, float zoom, Transform target)
    {
        arenaSize = size;
        arenaCenter = center;
        followZoom = Mathf.Max(0.1f, zoom);
        mode = Mode.FollowPlayer;
        if (target != null) followTarget = target;
        clampToArena = true;
        initialized = false;
        cam = GetComponent<Camera>();
        Apply(true);
    }

    private void OnEnable()
    {
        cam = GetComponent<Camera>();
        initialized = false;
        Apply(true);
    }

    private void Update()
    {
        Apply(false);
    }

    private void OnValidate()
    {
        cam = GetComponent<Camera>();
        if (!Application.isPlaying)
            Apply(true);
    }

    private void Apply(bool snap)
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (cam == null) return;

        cam.orthographic = true;

        if (mode == Mode.FitArena || followTarget == null)
        {
            cam.orthographicSize = Mathf.Max(
                arenaSize.y * 0.5f + padding,
                (arenaSize.x * 0.5f + padding) / Mathf.Max(0.01f, cam.aspect));

            transform.position = new Vector3(arenaCenter.x, arenaCenter.y, transform.position.z);
            initialized = false;
            return;
        }

        // Jangan sampai layar lebih lebar/tinggi dari arena (mis. aspect ratio
        // sangat lebar), supaya clamp kamera selalu bisa menahan dinding luar.
        float aspect = Mathf.Max(0.01f, cam.aspect);
        float safeZoom = Mathf.Min(
            followZoom,
            Mathf.Min(arenaSize.y * 0.5f, arenaSize.x * 0.5f / aspect));
        cam.orthographicSize = Mathf.Max(0.1f, safeZoom);

        Vector2 desired = followTarget.position;

        if (clampToArena)
        {
            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;
            float limitX = Mathf.Max(0f, arenaSize.x * 0.5f - halfWidth);
            float limitY = Mathf.Max(0f, arenaSize.y * 0.5f - halfHeight);

            desired.x = Mathf.Clamp(desired.x, arenaCenter.x - limitX, arenaCenter.x + limitX);
            desired.y = Mathf.Clamp(desired.y, arenaCenter.y - limitY, arenaCenter.y + limitY);
        }

        var targetPosition = new Vector3(desired.x, desired.y, transform.position.z);

        if (snap || !initialized || !Application.isPlaying)
        {
            transform.position = targetPosition;
            smoothVelocity = Vector3.zero;
            initialized = true;
        }
        else
        {
            transform.position = Vector3.SmoothDamp(
                transform.position, targetPosition, ref smoothVelocity, followSmoothTime);
        }
    }
}
