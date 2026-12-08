using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pistol yang menempel di tangan player, membidik ke kursor mouse,
/// memilih sprite per 8 arah, dan menembakkan peluru dengan recoil + muzzle flash.
/// </summary>
public class WeaponController : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private PlayerMovement player;
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private SpriteRenderer weaponRenderer;
    [SerializeField] private SpriteRenderer flashRenderer;

    [Header("Sprite Arah")]
    [SerializeField] private Sprite spriteSide;
    [SerializeField] private Sprite spriteDiagUp;
    [SerializeField] private Sprite spriteDiagDown;

    [Header("Tembakan")]
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField, Min(0.01f)] private float fireCooldown = 0.22f;
    [SerializeField, Min(0f)] private float bulletSpeed = 12f;
    [SerializeField, Min(0f)] private float muzzleDistance = 0.38f;
    [SerializeField, Min(0f)] private float recoilDistance = 0.07f;
    [SerializeField, Min(0f)] private float recoilTime = 0.08f;
    [SerializeField, Min(0f)] private float flashTime = 0.05f;

    private InputAction attackAction;
    private Camera targetCamera;
    private Vector2 aim = Vector2.right;
    private Vector3 baseWeaponLocalPosition;
    private float nextFireTime;
    private float recoilTimer;
    private float flashTimer;
    private int currentSector = -1;

    private void Awake()
    {
        targetCamera = Camera.main;

        if (player == null) player = GetComponentInParent<PlayerMovement>();
        if (weaponRenderer == null) weaponRenderer = GetComponent<SpriteRenderer>();
        if (weaponPivot == null) weaponPivot = transform.parent;

        baseWeaponLocalPosition = transform.localPosition;
        ApplySector(0);
    }

    private void OnEnable()
    {
        var actions = InputSystem.actions;
        if (actions == null) return;

        attackAction = actions.FindAction("Player/Attack", false);
        attackAction?.Enable();
    }

    private void OnDisable()
    {
        attackAction?.Disable();
    }

    private void Update()
    {
        aim = ReadAim();
        UpdatePose();
        UpdateRecoilAndFlash();
        HandleFire();
    }

    private Vector2 ReadAim()
    {
        if (targetCamera == null) targetCamera = Camera.main;

        var mouse = Mouse.current;
        if (mouse != null && targetCamera != null)
        {
            Vector2 screen = mouse.position.ReadValue();
            float depth = Mathf.Abs(targetCamera.transform.position.z);
            Vector3 world = targetCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            Vector2 direction = (Vector2)(world - weaponPivot.position);

            if (direction.sqrMagnitude > 0.0004f)
                return direction.normalized;
        }

        return player != null ? player.Facing : Vector2.right;
    }

    private void UpdatePose()
    {
        float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        int sector = Mathf.RoundToInt(angle / 45f);
        sector = ((sector % 8) + 8) % 8;

        if (sector != currentSector)
        {
            currentSector = sector;
            ApplySector(sector);
        }

        bool sideBody = player != null && player.IsSideFacing;
        float handX = sideBody ? 0.25f : 0.31f;
        if (aim.x < -0.01f) handX = -handX;
        weaponPivot.localPosition = new Vector3(handX, -0.19f, 0f);
    }

    private void ApplySector(int sector)
    {
        Sprite sprite = spriteSide;
        bool flip = false;
        float rotation = 0f;
        bool behind = false;

        switch (sector)
        {
            case 1:
                sprite = spriteDiagUp;
                break;
            case 2:
                rotation = 90f;
                behind = true;
                break;
            case 3:
                sprite = spriteDiagUp;
                flip = true;
                behind = true;
                break;
            case 4:
                flip = true;
                break;
            case 5:
                sprite = spriteDiagDown;
                flip = true;
                break;
            case 6:
                rotation = -90f;
                break;
            case 7:
                sprite = spriteDiagDown;
                break;
        }

        if (weaponRenderer == null) return;

        weaponRenderer.sprite = sprite;
        weaponRenderer.flipX = flip;
        weaponRenderer.sortingOrder = behind ? -1 : 1;
        transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
    }

    private void HandleFire()
    {
        if (attackAction == null || !attackAction.IsPressed()) return;
        if (Time.time < nextFireTime) return;

        nextFireTime = Time.time + fireCooldown;

        Vector3 muzzle = GetMuzzlePosition();
        if (bulletPrefab != null)
        {
            Bullet bullet = Instantiate(bulletPrefab, muzzle, Quaternion.identity);
            bullet.Initialize(aim, bulletSpeed);
        }

        recoilTimer = recoilTime;
        flashTimer = flashTime;

        if (flashRenderer != null)
        {
            flashRenderer.enabled = true;
            flashRenderer.transform.position = muzzle;
        }
    }

    private void UpdateRecoilAndFlash()
    {
        if (recoilTimer > 0f)
        {
            recoilTimer = Mathf.Max(0f, recoilTimer - Time.deltaTime);
            float strength = recoilTime > 0f ? recoilTimer / recoilTime : 0f;
            transform.localPosition = baseWeaponLocalPosition + (Vector3)(-aim * (recoilDistance * strength));
        }
        else
        {
            transform.localPosition = Vector3.Lerp(transform.localPosition, baseWeaponLocalPosition, Time.deltaTime * 20f);
        }

        if (flashTimer > 0f)
        {
            flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
            if (flashRenderer != null)
            {
                flashRenderer.transform.position = GetMuzzlePosition();
                flashRenderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
                if (flashTimer <= 0f) flashRenderer.enabled = false;
            }
        }
    }

    private Vector3 GetMuzzlePosition()
    {
        return weaponPivot.position + (Vector3)(aim * muzzleDistance);
    }
}
