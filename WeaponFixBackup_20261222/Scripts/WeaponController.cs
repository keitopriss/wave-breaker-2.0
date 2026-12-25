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
    [SerializeField, Min(1)] private int pelletsPerShot = 1;
    [SerializeField, Min(0f)] private float spreadAngle = 0f;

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

    // Sprite pistol asli (disimpan saat Awake, dikembalikan untuk pistol).
    private Sprite pistolSideSprite;
    private Sprite pistolDiagUpSprite;
    private Sprite pistolDiagDownSprite;

    // Sprite senjata lain dari Resources/Weapon (indeks: 0 pistol, 1 shotgun,
    // 2 rifle), dimuat sekali lalu dipakai ulang.
    private static readonly Sprite[] LoadoutSide = new Sprite[3];
    private static readonly Sprite[] LoadoutDiagUp = new Sprite[3];
    private static readonly Sprite[] LoadoutDiagDown = new Sprite[3];
    private static bool loadoutSpritesTried;

    /// <summary>Amunisi di magazine saat ini (0 - MagazineSize).</summary>
    public int CurrentAmmo => currentAmmo;

    /// <summary>Kapasitas magazine (default 6).</summary>
    public int MagazineSize => Mathf.Max(1, magazineSize);

    /// <summary>True saat pistol sedang di-reload.</summary>
    public bool IsReloading => isReloading;

    /// <summary>True saat tombol tembak sedang ditahan (dipakai HUD).</summary>
    public bool IsTriggerHeld => attackAction != null && attackAction.IsPressed();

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

        // Simpan sprite pistol asli sebelum loadout bisa menukarnya.
        pistolSideSprite = spriteSide;
        pistolDiagUpSprite = spriteDiagUp;
        pistolDiagDownSprite = spriteDiagDown;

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

    /// <summary>
    /// True kalau layar ditutup kurang dari 0,2 detik lalu.
    /// Nilai negatif (timestamp dari sesi Play sebelumnya) dianggap basi,
    /// karena Domain Reload bisa dimatikan di Enter Play Mode Options.
    /// </summary>
    private static bool RecentlyClosed(float closedAtUnscaledTime)
    {
        float elapsed = Time.unscaledTime - closedAtUnscaledTime;
        return elapsed >= 0f && elapsed < 0.2f;
    }

    private void HandleFire()
    {
        if (Time.timeScale <= 0f) return;

        // Jangan menembak tepat setelah layar level up / menu buff / menu jeda ditutup.
        // RecentlyClosed mengabaikan timestamp dari sesi Play sebelumnya.
        if (RecentlyClosed(LevelUpUI.LastClosedUnscaledTime)) return;
        if (RecentlyClosed(BuffMenuUI.LastClosedUnscaledTime)) return;
        if (RecentlyClosed(PauseMenuUI.LastClosedUnscaledTime)) return;
        if (BuffMenuUI.IsOpen) return;
        if (PauseMenuUI.IsOpen) return;
        if (GameOverUI.IsOpen) return;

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
            int pellets = Mathf.Max(1, pelletsPerShot);

            for (int i = 0; i < pellets; i++)
            {
                float t = pellets == 1 ? 0.5f : i / (float)(pellets - 1);
                float angle = Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, t);
                Vector2 direction = Rotate(aim, angle);

                Bullet bullet = Instantiate(bulletPrefab, muzzle, Quaternion.identity);
                bullet.Initialize(direction, bulletSpeed, bulletDamage);
            }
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

    /// <summary>
    /// Pasang statistik senjata sesuai pilihan di menu. Nilai di-set absolut
    /// (bukan dikali) supaya aman dipanggil ulang saat scene dimuat kembali.
    /// 0 = Pistol, 1 = Shotgun, 2 = Rifle.
    /// </summary>
    public void ApplyLoadout(int weaponIndex)
    {
        switch (weaponIndex)
        {
            case 1: // SHOTGUN: 6 peluru menyebar, lambat tapi mematikan.
                fireCooldown = 0.75f;
                bulletSpeed = 11f;
                bulletDamage = 1;
                pelletsPerShot = 6;
                spreadAngle = 24f;
                magazineSize = 4;
                reloadTime = 2f;
                muzzleDistance = 0.5f;
                recoilDistance = 0.16f;
                recoilTime = 0.14f;
                flashTime = 0.09f;
                reloadShakeAmplitude = 0.035f;
                ApplyWeaponSprites(1);
                ApplyVisual(Color.white, 1f);
                break;

            case 2: // RIFLE: tembakan cepat, magazine besar, peluru lebih kencang.
                fireCooldown = 0.1f;
                bulletSpeed = 15f;
                bulletDamage = 1;
                pelletsPerShot = 1;
                spreadAngle = 0f;
                magazineSize = 15;
                reloadTime = 1.7f;
                muzzleDistance = 0.44f;
                recoilDistance = 0.05f;
                recoilTime = 0.06f;
                flashTime = 0.04f;
                reloadShakeAmplitude = 0.012f;
                ApplyWeaponSprites(2);
                ApplyVisual(Color.white, 1f);
                break;

            default: // PISTOL bawaan.
                fireCooldown = 0.22f;
                bulletSpeed = 12f;
                bulletDamage = 1;
                pelletsPerShot = 1;
                spreadAngle = 0f;
                magazineSize = 6;
                reloadTime = 1.5f;
                muzzleDistance = 0.38f;
                recoilDistance = 0.07f;
                recoilTime = 0.08f;
                flashTime = 0.05f;
                reloadShakeAmplitude = 0.02f;
                ApplyWeaponSprites(0);
                ApplyVisual(Color.white, 1f);
                break;
        }

        isReloading = false;
        reloadTimer = 0f;
        currentAmmo = MagazineSize;
        nextFireTime = Time.time + 0.05f;

        if (currentSector >= 0) ApplySector(currentSector);
    }

    private void ApplyVisual(Color tint, float scale)
    {
        if (weaponRenderer != null) weaponRenderer.color = tint;
        transform.localScale = new Vector3(scale, scale, 1f);
    }

    /// <summary>
    /// Tukar sprite senjata sesuai loadout: 0 pistol (sprite asli scene),
    /// 1 shotgun, 2 rifle. Shotgun & rifle memakai aset di Resources/Weapon;
    /// kalau asetnya belum ada, sprite pistol tetap dipakai.
    /// </summary>
    private void ApplyWeaponSprites(int weaponIndex)
    {
        if (weaponIndex != 0) LoadLoadoutSprites();

        int index = Mathf.Clamp(weaponIndex, 0, 2);
        Sprite side = LoadoutSide[index];
        Sprite diagUp = LoadoutDiagUp[index];
        Sprite diagDown = LoadoutDiagDown[index];

        if (side != null) spriteSide = side;
        if (diagUp != null) spriteDiagUp = diagUp;
        if (diagDown != null) spriteDiagDown = diagDown;
    }

    private static void LoadLoadoutSprites()
    {
        if (loadoutSpritesTried) return;
        loadoutSpritesTried = true;

        LoadoutSide[0] = null; // pistol selalu dari scene (disimpan per instance)
        LoadoutDiagUp[0] = null;
        LoadoutDiagDown[0] = null;

        Sprite[] sprites = Resources.LoadAll<Sprite>("Weapon");
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite == null) continue;

            string name = sprite.name;

            if (name.Contains("shotgun_side")) { LoadoutSide[1] ??= sprite; }
            else if (name.Contains("shotgun_diag_up")) { LoadoutDiagUp[1] ??= sprite; }
            else if (name.Contains("shotgun_diag_down")) { LoadoutDiagDown[1] ??= sprite; }
            else if (name.Contains("rifle_side")) { LoadoutSide[2] ??= sprite; }
            else if (name.Contains("rifle_diag_up")) { LoadoutDiagUp[2] ??= sprite; }
            else if (name.Contains("rifle_diag_down")) { LoadoutDiagDown[2] ??= sprite; }
        }

        if (LoadoutSide[1] == null || LoadoutDiagUp[1] == null || LoadoutDiagDown[1] == null)
        {
            Debug.LogWarning("[WeaponController] Sprite shotgun tidak lengkap di Resources/Weapon. " +
                "Pastikan shotgun_side/diag_up/diag_down ter-import sebagai Sprite.");
        }

        if (LoadoutSide[2] == null || LoadoutDiagUp[2] == null || LoadoutDiagDown[2] == null)
        {
            Debug.LogWarning("[WeaponController] Sprite rifle tidak lengkap di Resources/Weapon. " +
                "Pastikan rifle_side/diag_up/diag_down ter-import sebagai Sprite.");
        }
    }

    private static Vector2 Rotate(Vector2 direction, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector2(
            direction.x * cos - direction.y * sin,
            direction.x * sin + direction.y * cos);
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
