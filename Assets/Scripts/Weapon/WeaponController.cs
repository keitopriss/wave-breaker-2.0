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
    [SerializeField, Min(1)] private int bulletDamage = 1;
    [SerializeField, Min(0f)] private float muzzleDistance = 0.38f;
    [SerializeField, Min(0f)] private float recoilDistance = 0.07f;
    [SerializeField, Min(0f)] private float recoilTime = 0.08f;
    [SerializeField, Min(0f)] private float flashTime = 0.05f;

    [Header("Amunisi")]
    [SerializeField, Min(1)] private int magazineSize = 6;
    [SerializeField, Min(0.01f)] private float reloadTime = 1.5f;
    [SerializeField, Min(0f)] private float reloadShakeAmplitude = 0.02f;
    [SerializeField, Min(0f)] private float reloadShakeFrequency = 55f;

    private InputAction attackAction;
    private Camera targetCamera;
    private Vector2 aim = Vector2.right;
    private Vector3 baseWeaponLocalPosition;
    private float nextFireTime;
    private float recoilTimer;
    private float flashTimer;
    private int currentSector = -1;

    private int currentAmmo;
    private bool isReloading;
    private float reloadTimer;

    /// <summary>Amunisi di magazine saat ini (0 - MagazineSize).</summary>
    public int CurrentAmmo => currentAmmo;

    /// <summary>Kapasitas magazine (default 6).</summary>
    public int MagazineSize => Mathf.Max(1, magazineSize);

    /// <summary>True saat pistol sedang di-reload.</summary>
    public bool IsReloading => isReloading;

    /// <summary>Progres reload 0..1 (0 kalau tidak sedang reload).</summary>
    public float ReloadProgress =>
        isReloading ? Mathf.Clamp01(reloadTimer / Mathf.Max(0.01f, reloadTime)) : 0f;

    /// <summary>Durasi reload dalam detik.</summary>
    public float ReloadTime => reloadTime;

    private void Awake()
    {
        targetCamera = Camera.main;

        if (player == null) player = GetComponentInParent<PlayerMovement>();
        if (weaponRenderer == null) weaponRenderer = GetComponent<SpriteRenderer>();
        if (weaponPivot == null) weaponPivot = transform.parent;

        baseWeaponLocalPosition = transform.localPosition;
        currentAmmo = MagazineSize;
        ApplySector(0);
        EnsureAmmoHud();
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

    /// <summary>
    /// Pastikan HUD ammo ada. Kalau scene belum punya objek AmmoHud
    /// (mis. scene lama), buat otomatis saat Play supaya indikator tetap tampil.
    /// HUD sekarang menempel di kamera (bukan di atas kepala player).
    /// </summary>
    private void EnsureAmmoHud()
    {
        var existing = FindAnyObjectByType<AmmoHud>(FindObjectsInactive.Include);
        if (existing != null)
        {
            existing.Configure(this);
            return;
        }

        var cam = Camera.main;

        var hudGo = new GameObject("AmmoHud");
        if (cam != null) hudGo.transform.SetParent(cam.transform, false);

        var hud = hudGo.AddComponent<AmmoHud>();
        hud.Configure(this);
    }

    private void Update()
    {
        aim = ReadAim();
        UpdateReload();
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
        float handY = -0.19f;

        if (aim.x < -0.01f) handX = -handX;

        // Getar kecil selama reload supaya terasa pistol sedang diisi.
        if (isReloading && reloadShakeAmplitude > 0f && reloadShakeFrequency > 0f)
        {
            float phase = Time.time * reloadShakeFrequency;
            handX += Mathf.Sin(phase * 0.7f) * reloadShakeAmplitude * 0.5f;
            handY += Mathf.Sin(phase) * reloadShakeAmplitude;
        }

        weaponPivot.localPosition = new Vector3(handX, handY, 0f);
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
        if (Time.timeScale <= 0f) return;

        // Jangan menembak tepat setelah layar level up / menu buff ditutup.
        if (Time.unscaledTime - LevelUpUI.LastClosedUnscaledTime < 0.2f) return;
        if (Time.unscaledTime - BuffMenuUI.LastClosedUnscaledTime < 0.2f) return;
        if (BuffMenuUI.IsOpen) return;

        if (attackAction == null || !attackAction.IsPressed()) return;
        if (isReloading) return;
        if (currentAmmo <= 0)
        {
            StartReload();
            return;
        }
        if (Time.time < nextFireTime) return;

        nextFireTime = Time.time + fireCooldown;
        currentAmmo--;

        Vector3 muzzle = GetMuzzlePosition();
        if (bulletPrefab != null)
        {
            Bullet bullet = Instantiate(bulletPrefab, muzzle, Quaternion.identity);
            bullet.Initialize(aim, bulletSpeed, bulletDamage);
        }

        recoilTimer = recoilTime;
        flashTimer = flashTime;

        if (flashRenderer != null)
        {
            flashRenderer.enabled = true;
            flashRenderer.transform.position = muzzle;
        }

        if (currentAmmo <= 0) StartReload();
    }

    private void StartReload()
    {
        if (isReloading) return;

        isReloading = true;
        reloadTimer = 0f;
        flashTimer = 0f;
        if (flashRenderer != null) flashRenderer.enabled = false;
    }

    private void UpdateReload()
    {
        if (!isReloading)
        {
            // Jaga-jaga kalau magazine dikosongkan dari luar (mis. upgrade).
            if (currentAmmo <= 0) StartReload();
            return;
        }

        reloadTimer += Time.deltaTime;
        if (reloadTimer < reloadTime) return;

        isReloading = false;
        reloadTimer = 0f;
        currentAmmo = MagazineSize;

        // Beri jeda kecil supaya tidak menembak di frame yang sama dengan selesainya reload.
        nextFireTime = Time.time + 0.05f;
    }

    /// <summary>Isi magazine penuh dan batalkan reload (dipakai upgrade/pickup nanti).</summary>
    public void RefillAmmo()
    {
        isReloading = false;
        reloadTimer = 0f;
        currentAmmo = MagazineSize;
    }

    /// <summary>Ubah kapasitas magazine saat runtime (mis. kartu upgrade).</summary>
    public void SetMagazineSize(int size, bool refill = true)
    {
        magazineSize = Mathf.Max(1, size);
        if (refill) RefillAmmo();
        else currentAmmo = Mathf.Min(currentAmmo, magazineSize);
    }

    /// <summary>Damage peluru saat ini.</summary>
    public int BulletDamage => bulletDamage;

    /// <summary>Jeda antar tembakan (detik).</summary>
    public float FireCooldown => fireCooldown;

    /// <summary>Kecepatan peluru saat ini.</summary>
    public float BulletSpeed => bulletSpeed;

    /// <summary>Tambah damage peluru (upgrade DMG).</summary>
    public void AddDamage(int amount)
    {
        if (amount <= 0) return;
        bulletDamage = Mathf.Clamp(bulletDamage + amount, 1, 99);
    }

    /// <summary>Percepat jeda tembak. factor &lt; 1 = lebih cepat.</summary>
    public void MultiplyFireCooldown(float factor)
    {
        fireCooldown = Mathf.Clamp(fireCooldown * Mathf.Clamp(factor, 0.2f, 2f), 0.05f, 2f);
    }

    /// <summary>Tambah kapasitas magazine tanpa mengosongkan ammo sekarang.</summary>
    public void AddMagazine(int amount)
    {
        if (amount <= 0) return;

        magazineSize = Mathf.Clamp(magazineSize + amount, 1, 99);
        if (!isReloading) currentAmmo = Mathf.Min(magazineSize, currentAmmo + amount);
    }

    /// <summary>Ubah durasi reload. factor &lt; 1 = lebih cepat.</summary>
    public void MultiplyReloadTime(float factor)
    {
        reloadTime = Mathf.Clamp(reloadTime * Mathf.Clamp(factor, 0.2f, 2f), 0.2f, 10f);
    }

    /// <summary>Ubah kecepatan peluru (upgrade Bullet Speed).</summary>
    public void MultiplyBulletSpeed(float factor)
    {
        bulletSpeed = Mathf.Clamp(bulletSpeed * Mathf.Clamp(factor, 0.2f, 3f), 1f, 40f);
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
