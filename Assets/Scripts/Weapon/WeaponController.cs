using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Senjata yang menempel di tangan player, membidik ke kursor mouse dengan
/// satu sprite master yang diputar kontinu ke arah aim, dan menembakkan peluru
/// dengan recoil + muzzle flash.
/// </summary>
public class WeaponController : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private PlayerMovement player;
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private SpriteRenderer weaponRenderer;
    [SerializeField] private SpriteRenderer flashRenderer;

    [Header("Sprite Senjata")]
    [SerializeField] private Sprite spriteSide;
    [SerializeField] private Sprite spriteDiagUp;
    [SerializeField] private Sprite spriteDiagDown;

    [Header("Tembakan")]
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField, Min(0.01f)] private float fireCooldown = 0.22f;
    [SerializeField, Min(0f)] private float bulletSpeed = 12f;
    [SerializeField, Min(1)] private int bulletDamage = 1;
    [SerializeField, Min(0f)] private float muzzleDistance = 1f;
    // Jarak mulut laras dari garis gagang (ke atas gambar) dalam unit dunia.
    // Dipakai supaya muzzle flash dan titik spawn peluru tepat di ujung laras.
    [SerializeField] private float muzzleSideOffset = 0.125f;
    [SerializeField, Min(0f)] private float recoilDistance = 0.07f;
    [SerializeField, Min(0f)] private float recoilTime = 0.08f;
    [SerializeField, Min(0f)] private float flashTime = 0.05f;
    [SerializeField, Min(1)] private int pelletsPerShot = 1;
    [SerializeField, Min(0f)] private float spreadAngle = 0f;

    // Tembakan jarak sangat dekat: peluru lahir di ujung laras, jadi musuh yang
    // menempel pada player bisa berada di dalam / sudah terlewati titik spawn
    // (OnTriggerEnter2D peluru tidak pernah terpanggil). Sapuan ini menutup
    // koridor dari gagang sampai sedikit melewati ujung laras. Extra reach
    // menutup radius collider musuh yang pusatnya masih di depan ujung laras.
    private const float PointBlankExtraReach = 0.5f;

    // Skala visual senjata relatif terhadap tinggi karakter di game. Pivot
    // sprite berada di gagang, jadi mengecilkan scale tidak menggeser posisi
    // di tangan. Titik ujung laras (muzzleDistance/muzzleSideOffset) dan scale
    // muzzle flash ikut dikalikan konstanta ini supaya peluru + flash tetap
    // lahir tepat di ujung laras yang baru.
    private const float WeaponVisualScale = 0.60f;
    private readonly Collider2D[] pointBlankBuffer = new Collider2D[16];
    private ContactFilter2D pointBlankFilter;
    private float bulletRadius = 0.09f;

    [Header("Amunisi")]
    [SerializeField, Min(1)] private int magazineSize = 6;
    [SerializeField, Min(0.01f)] private float reloadTime = 1.5f;
    [SerializeField, Min(0f)] private float reloadShakeAmplitude = 0.02f;
    [SerializeField, Min(0f)] private float reloadShakeFrequency = 55f;

    private InputAction attackAction;
    private ReloadIndicator reloadIndicator;
    private Camera targetCamera;
    private Vector2 aim = Vector2.right;
    private Vector3 baseWeaponLocalPosition;
    private Vector3 baseFlashLocalScale = Vector3.one;
    private float nextFireTime;
    private float recoilTimer;
    private float flashTimer;
    private int currentWeaponIndex;
    private float currentBarrelAngle;
    private bool flipAim;

    private int currentAmmo;
    private bool isReloading;
    private float reloadTimer;

    /// <summary>
    /// Dipanggil sekali setiap tembakan berhasil (setelah ammo berkurang).
    /// Parameter: posisi moncong dan arah bidik. Dipakai skill Scarlett
    /// (gelombang api tiap tembakan ke-3).
    /// </summary>
    public event System.Action<Vector2, Vector2> Fired;

    // Sprite pistol asli (disimpan saat Awake, dikembalikan untuk pistol).
    private Sprite pistolSideSprite;
    private Sprite pistolDiagUpSprite;
    private Sprite pistolDiagDownSprite;

    // Sprite senjata lain dari Resources/Weapon (indeks: 0 pistol, 1 shotgun,
    // 2 rifle, 3 sniper), dimuat sekali lalu dipakai ulang. Side adalah sprite
    // master untuk semua arah (diputar kontinu). Diag tetap dimuat supaya field
    // serialized di scene/editor tidak kosong, tetapi tidak dipakai saat aim.
    private static readonly Sprite[] LoadoutSide = new Sprite[4];
    private static readonly Sprite[] LoadoutDiagUp = new Sprite[4];
    private static readonly Sprite[] LoadoutDiagDown = new Sprite[4];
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

    /// <summary>Senjata aktif dari menu: 0 pistol, 1 shotgun, 2 rifle (dipakai HUD).</summary>
    public int CurrentWeaponIndex => currentWeaponIndex;

    /// <summary>Sprite master senjata aktif (dipakai ikon mini di HUD).</summary>
    public Sprite SideSprite => spriteSide;

    /// <summary>Arah bidik saat ini (vektor satuan).</summary>
    public Vector2 AimDirection => aim;

    private void Awake()
    {
        targetCamera = Camera.main;

        if (player == null) player = GetComponentInParent<PlayerMovement>();
        if (weaponRenderer == null) weaponRenderer = GetComponent<SpriteRenderer>();
        if (weaponPivot == null) weaponPivot = transform.parent;

        // Filter sapuan point-blank: semua layer, tanpa trigger (orb/koin/proyektil).
        pointBlankFilter = new ContactFilter2D();
        pointBlankFilter.useTriggers = false;
        pointBlankFilter.SetLayerMask(Physics2D.AllLayers);
        pointBlankFilter.useDepth = false;

        // Radius peluru diambil dari prefab supaya koridor sapuan sama dengan
        // collider peluru yang sebenarnya.
        if (bulletPrefab != null)
        {
            var bulletCollider = bulletPrefab.GetComponent<CircleCollider2D>();
            if (bulletCollider != null)
            {
                float scale = Mathf.Abs(bulletPrefab.transform.localScale.x);
                bulletRadius = Mathf.Max(0.02f, bulletCollider.radius * scale);
            }
        }

        baseWeaponLocalPosition = transform.localPosition;

        // Flash adalah sibling senjata (bukan anak), jadi skalanya disimpan
        // lalu diskalakan manual di ApplyVisual.
        if (flashRenderer != null) baseFlashLocalScale = flashRenderer.transform.localScale;

        // Nilai pistol bawaan dari scene masih dalam skala penuh; sesuaikan
        // sejak frame pertama supaya senjata tidak sempat tampil besar.
        muzzleDistance *= WeaponVisualScale;
        muzzleSideOffset *= WeaponVisualScale;
        ApplyVisual(Color.white, WeaponVisualScale);

        // Simpan sprite pistol asli sebelum loadout bisa menukarnya.
        pistolSideSprite = spriteSide;
        pistolDiagUpSprite = spriteDiagUp;
        pistolDiagDownSprite = spriteDiagDown;

        currentAmmo = MagazineSize;
        ApplyAimPose();
        EnsureAmmoHud();
        EnsureReloadIndicator();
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

    /// <summary>Pastikan bar reload di atas kepala player ada dan menempel ke senjata ini.</summary>
    private void EnsureReloadIndicator()
    {
        if (reloadIndicator == null)
        {
            reloadIndicator = FindAnyObjectByType<ReloadIndicator>(FindObjectsInactive.Include);
            if (reloadIndicator == null)
            {
                var go = new GameObject("ReloadIndicator");
                reloadIndicator = go.AddComponent<ReloadIndicator>();
            }
        }

        Transform follow = player != null ? player.transform : transform.root;
        reloadIndicator.Configure(this, follow);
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
        ApplyAimPose();

        bool sideBody = player != null && player.IsSideFacing;

        // Posisi gagang kontinu mengikuti arah bidik: tidak lagi melompat ke
        // sisi lain saat aim melewati garis vertikal.
        float handX = aim.x * (sideBody ? 0.25f : 0.31f);
        float handY = -0.19f;

        // Reload: pola yang sama untuk semua senjata — senjata sedikit turun
        // lalu kembali, ditambah getar kecil supaya terasa sedang diisi ulang.
        if (isReloading)
        {
            float progress = Mathf.Clamp01(ReloadProgress);
            handY -= Mathf.Sin(progress * Mathf.PI) * 0.05f;

            if (reloadShakeAmplitude > 0f && reloadShakeFrequency > 0f)
            {
                float phase = Time.time * reloadShakeFrequency;
                handX += Mathf.Sin(phase * 0.7f) * reloadShakeAmplitude * 0.5f;
                handY += Mathf.Sin(phase) * reloadShakeAmplitude;
            }
        }

        weaponPivot.localPosition = new Vector3(handX, handY, 0f);
    }

    /// <summary>
    /// Pakai satu sprite master (side) untuk semua arah lalu putar continuously ke
    /// arah aim. Saat membidik ke kiri sprite dicerminkan (flipX) dan rotasinya
    /// dikoreksi 180° agar laras tetap menunjuk kursor.
    /// </summary>
    private void ApplyAimPose()
    {
        float aimAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        currentBarrelAngle = aimAngle;

        // Histeresis pencerminan supaya tidak berkedip tepat di arah atas/bawah.
        if (aim.x < -0.15f) flipAim = true;
        else if (aim.x > 0.15f) flipAim = false;

        float rotation = flipAim ? aimAngle - 180f : aimAngle;

        if (weaponRenderer != null)
        {
            weaponRenderer.sprite = spriteSide;
            weaponRenderer.flipX = flipAim;
            // Selalu di depan player, ke arah mana pun.
            weaponRenderer.sortingOrder = 1;
        }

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

                // Musuh yang sudah menempel/terlalu dekat: titik spawn peluru
                // berada di dalam atau sudah melewati collider-nya, jadi peluru
                // tidak akan pernah "masuk" (OnTriggerEnter2D tidak terpanggil).
                // Untuk kasus itu damage diterapkan langsung per pellet.
                Vector3 grip = weaponPivot != null ? weaponPivot.position : transform.position;
                if (TryPointBlankHit(grip, direction)) continue;

                Bullet bullet = Instantiate(bulletPrefab, muzzle, Quaternion.identity);
                bullet.Initialize(direction, bulletSpeed, bulletDamage, currentWeaponIndex == 3);
            }
        }

        recoilTimer = recoilTime;
        flashTimer = flashTime;

        // SFX tembakan per jenis senjata (proxy Kenney, lihat GameAudio).
        GameAudio.Play(currentWeaponIndex == 1 ? "shoot_shotgun"
            : currentWeaponIndex == 2 ? "shoot_rifle"
            : currentWeaponIndex == 3 ? "shoot_sniper" : "shoot_pistol");

        if (flashRenderer != null)
        {
            flashRenderer.enabled = true;
            flashRenderer.transform.position = muzzle;
        }

        // Skill karakter mendengarkan event ini (Scarlett: tiap tembakan ke-3).
        Fired?.Invoke(muzzle, aim);

        if (currentAmmo <= 0) StartReload();
    }

    /// <summary>
    /// Cek tembakan jarak sangat dekat. Peluru lahir di ujung laras (sejauh
    /// muzzleDistance dari gagang), jadi musuh yang berdekatan dengan player
    /// bisa berada di dalam atau sudah terlewati titik spawn sehingga peluru
    /// tidak pernah memicu OnTriggerEnter2D. Sapu koridor peluru (lingkaran
    /// sebesar radius peluru, berjarak rapat) dari gagang sampai sedikit
    /// melewati ujung laras. Kalau benda solid pertama yang tersentuh adalah
    /// target damageable, damage langsung diterapkan dan peluru pellet itu
    /// tidak di-spawn. Kalau solid pertama adalah dinding/prop, peluru tetap
    /// di-spawn seperti biasa (tidak menembus dinding).
    /// </summary>
    private bool TryPointBlankHit(Vector3 gripPosition, Vector2 direction)
    {
        float reach = Mathf.Max(0f, muzzleDistance) + PointBlankExtraReach;
        // Langkah setengah radius: koridor tersapu rapat tanpa lubang.
        float step = Mathf.Max(0.03f, bulletRadius * 0.5f);
        int samples = Mathf.CeilToInt(reach / step);
        Vector2 origin = gripPosition;

        // Sniper (pierce): koridor yang sama mengenai SEMUA musuh unik sampai
        // penghalang solid pertama, bukan hanya musuh pertama.
        bool pierceWeapon = currentWeaponIndex == 3;
        var pierceHits = new List<IDamageable>();

        for (int i = 0; i <= samples; i++)
        {
            Vector2 point = origin + direction * Mathf.Min(i * step, reach);
            int count = Physics2D.OverlapCircle(point, bulletRadius, pointBlankFilter, pointBlankBuffer);
            if (count <= 0) continue;

            bool blocked = false;
            IDamageable target = null;

            for (int h = 0; h < count; h++)
            {
                Collider2D col = pointBlankBuffer[h];
                if (col == null || col.isTrigger) continue;
                if (col.GetComponentInParent<PlayerMovement>() != null) continue;

                var damageable = col.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    if (target == null) target = damageable;
                }
                else
                {
                    blocked = true;
                }
            }

            if (pierceWeapon)
            {
                if (target != null && !pierceHits.Contains(target)) pierceHits.Add(target);

                if (!blocked) continue;

                foreach (IDamageable hit in pierceHits) hit.TakeHit(bulletDamage);
                return pierceHits.Count > 0;
            }

            if (target != null && !blocked)
            {
                target.TakeHit(bulletDamage);
                return true;
            }

            // Ada benda solid di koridor: kalau itu musuh (tercampur collider
            // non-damageable) biarkan peluru biasa yang menangani; kalau murni
            // penghalang, jangan tembus.
            if (target != null || blocked) return false;
        }

        if (pierceWeapon && pierceHits.Count > 0)
        {
            foreach (IDamageable hit in pierceHits) hit.TakeHit(bulletDamage);
            return true;
        }

        return false;
    }

    private void StartReload()
    {
        if (isReloading) return;

        isReloading = true;
        reloadTimer = 0f;
        flashTimer = 0f;
        GameAudio.Play("reload_start");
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
        GameAudio.Play("reload_done");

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
    /// 0 = Pistol, 1 = Shotgun, 2 = Rifle, 3 = Sniper (pierce).
    /// </summary>
    public void ApplyLoadout(int weaponIndex)
    {
        switch (weaponIndex)
        {
            case 1: // SHOTGUN: 6 peluru menyebar, lambat tapi mematikan.
                currentWeaponIndex = 1;
                fireCooldown = 0.75f;
                bulletSpeed = 11f;
                bulletDamage = 1;
                pelletsPerShot = 6;
                spreadAngle = 24f;
                magazineSize = 4;
                reloadTime = 2f;
                // Ujung laras shotgun = 19 px dari gagang (PPU 16), 1,5 px di atasnya.
                muzzleDistance = 1.1875f * WeaponVisualScale;
                muzzleSideOffset = 0.09375f * WeaponVisualScale;
                recoilDistance = 0.16f;
                recoilTime = 0.14f;
                flashTime = 0.09f;
                reloadShakeAmplitude = 0.035f;
                ApplyWeaponSprites(1);
                ApplyVisual(Color.white, WeaponVisualScale);
                break;

            case 2: // RIFLE: tembakan cepat, magazine besar, peluru lebih kencang.
                currentWeaponIndex = 2;
                fireCooldown = 0.1f;
                bulletSpeed = 15f;
                bulletDamage = 1;
                pelletsPerShot = 1;
                spreadAngle = 0f;
                magazineSize = 15;
                reloadTime = 1.7f;
                // Ujung laras rifle = 21 px dari gagang (PPU 16), 0,5 px di atasnya.
                muzzleDistance = 1.3125f * WeaponVisualScale;
                muzzleSideOffset = 0.03125f * WeaponVisualScale;
                recoilDistance = 0.05f;
                recoilTime = 0.06f;
                flashTime = 0.04f;
                reloadShakeAmplitude = 0.012f;
                ApplyWeaponSprites(2);
                ApplyVisual(Color.white, WeaponVisualScale);
                break;

            case 3: // SNIPER: lambat, damage 5, peluru menembus semua musuh segaris.
                currentWeaponIndex = 3;
                fireCooldown = 1.1f;
                bulletSpeed = 22f;
                bulletDamage = 5;
                pelletsPerShot = 1;
                spreadAngle = 0f;
                magazineSize = 4;
                reloadTime = 2.2f;
                // Ujung laras sniper = 33 px dari gagang (PPU 16), 1 px di atasnya.
                muzzleDistance = 2.0625f * WeaponVisualScale;
                muzzleSideOffset = 0.0625f * WeaponVisualScale;
                recoilDistance = 0.22f;
                recoilTime = 0.18f;
                flashTime = 0.12f;
                reloadShakeAmplitude = 0.04f;
                ApplyWeaponSprites(3);
                ApplyVisual(Color.white, WeaponVisualScale);
                break;

            default: // PISTOL bawaan.
                currentWeaponIndex = 0;
                fireCooldown = 0.22f;
                bulletSpeed = 12f;
                bulletDamage = 1;
                pelletsPerShot = 1;
                spreadAngle = 0f;
                magazineSize = 6;
                reloadTime = 1.5f;
                // Ujung laras pistol = 16 px dari gagang (PPU 16).
                muzzleDistance = 1f * WeaponVisualScale;
                muzzleSideOffset = 0.125f * WeaponVisualScale;
                recoilDistance = 0.07f;
                recoilTime = 0.08f;
                // Flash dinormalisasi sebagai proporsi cooldown (klamp 0.04-0.09)
                // supaya tidak strobo di rifle dan tidak terlalu singkat di pistol.
                flashTime = 0.07f;
                reloadShakeAmplitude = 0.02f;
                ApplyWeaponSprites(0);
                ApplyVisual(Color.white, WeaponVisualScale);
                break;
        }

        isReloading = false;
        reloadTimer = 0f;
        currentAmmo = MagazineSize;
        nextFireTime = Time.time + 0.05f;

        ApplyAimPose();
    }

    private void ApplyVisual(Color tint, float scale)
    {
        if (weaponRenderer != null) weaponRenderer.color = tint;
        transform.localScale = new Vector3(scale, scale, 1f);
        // Flash adalah sibling, jadi ikut diskalakan manual di sini.
        if (flashRenderer != null)
            flashRenderer.transform.localScale = baseFlashLocalScale * scale;
    }

    /// <summary>
    /// Tukar sprite senjata sesuai loadout: 0 pistol, 1 shotgun, 2 rifle.
    /// Sprite side adalah master untuk semua arah (diputar kontinu); kalau
    /// sprite pistol di Resources belum ada, dipakai sprite asli scene.
    /// </summary>
    private void ApplyWeaponSprites(int weaponIndex)
    {
        LoadLoadoutSprites();

        int index = Mathf.Clamp(weaponIndex, 0, 3);
        Sprite side = LoadoutSide[index];
        Sprite diagUp = LoadoutDiagUp[index];
        Sprite diagDown = LoadoutDiagDown[index];

        if (index == 0)
        {
            side ??= pistolSideSprite;
            diagUp ??= pistolDiagUpSprite;
            diagDown ??= pistolDiagDownSprite;
        }

        // Sniper tanpa sprite sendiri (setup belum dijalankan): pakai rifle.
        if (index == 3 && (side == null || diagUp == null || diagDown == null))
        {
            side ??= LoadoutSide[2];
            diagUp ??= LoadoutDiagUp[2];
            diagDown ??= LoadoutDiagDown[2];
        }

        if (side != null) spriteSide = side;
        if (diagUp != null) spriteDiagUp = diagUp;
        if (diagDown != null) spriteDiagDown = diagDown;
    }

    private static void LoadLoadoutSprites()
    {
        if (loadoutSpritesTried) return;
        loadoutSpritesTried = true;

        Sprite[] sprites = Resources.LoadAll<Sprite>("Weapon");
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite == null) continue;

            string name = sprite.name;

            if (name.Contains("pistol_side")) { LoadoutSide[0] ??= sprite; }
            else if (name.Contains("pistol_diag_up")) { LoadoutDiagUp[0] ??= sprite; }
            else if (name.Contains("pistol_diag_down")) { LoadoutDiagDown[0] ??= sprite; }
            else if (name.Contains("shotgun_side")) { LoadoutSide[1] ??= sprite; }
            else if (name.Contains("shotgun_diag_up")) { LoadoutDiagUp[1] ??= sprite; }
            else if (name.Contains("shotgun_diag_down")) { LoadoutDiagDown[1] ??= sprite; }
            else if (name.Contains("rifle_side")) { LoadoutSide[2] ??= sprite; }
            else if (name.Contains("rifle_diag_up")) { LoadoutDiagUp[2] ??= sprite; }
            else if (name.Contains("rifle_diag_down")) { LoadoutDiagDown[2] ??= sprite; }
            else if (name.Contains("sniper_side")) { LoadoutSide[3] ??= sprite; }
            else if (name.Contains("sniper_diag_up")) { LoadoutDiagUp[3] ??= sprite; }
            else if (name.Contains("sniper_diag_down")) { LoadoutDiagDown[3] ??= sprite; }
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

        if (LoadoutSide[3] == null || LoadoutDiagUp[3] == null || LoadoutDiagDown[3] == null)
        {
            Debug.LogWarning("[WeaponController] Sprite sniper tidak lengkap di Resources/Weapon " +
                "(fallback ke sprite rifle). Jalankan Tools > Wave Breaker > Setup Sniper Sprite.");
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
        // Satu kurva recoil yang sama untuk semua senjata (ease-out kuadratik):
        // jarak puncak berbeda per senjata, pola waktu pulihnya seragam dan
        // berakhir tepat di posisi dasar tanpa loncatan saat timer habis.
        if (recoilTimer > 0f)
        {
            recoilTimer = Mathf.Max(0f, recoilTimer - Time.deltaTime);
            float strength = recoilTime > 0f ? recoilTimer / recoilTime : 0f;
            float ease = strength * strength;
            transform.localPosition = baseWeaponLocalPosition + (Vector3)(-aim * (recoilDistance * ease));
        }
        else
        {
            transform.localPosition = baseWeaponLocalPosition;
        }

        if (flashTimer > 0f)
        {
            flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
            if (flashRenderer != null)
            {
                flashRenderer.transform.position = GetMuzzlePosition();
                // Flash mengikuti arah laras aktual supaya selalu sejajar barrel.
                flashRenderer.transform.rotation = Quaternion.Euler(0f, 0f, currentBarrelAngle);
                if (flashTimer <= 0f) flashRenderer.enabled = false;
            }
        }
    }

    private Vector3 GetMuzzlePosition()
    {
        float rad = currentBarrelAngle * Mathf.Deg2Rad;
        Vector2 barrelDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

        // Laras berada sedikit di atas garis gagang pada sprite. Saat sprite
        // dicerminkan, sisi "atas" itu ikut berbalik, jadi arah offset-nya
        // menyesuaikan flipAim.
        Vector2 sideDir = new Vector2(-barrelDir.y, barrelDir.x);
        if (flipAim) sideDir = -sideDir;

        Vector3 origin = weaponPivot.position;
        return origin + (Vector3)(barrelDir * muzzleDistance + sideDir * muzzleSideOffset);
    }
}
