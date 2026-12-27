using UnityEngine;

/// <summary>
/// Skill karakter Scarlett: setiap tembakan ke-3 melontarkan gelombang api
/// (FlameWave) ke arah bidik. Gelombang menembus musuh dan membakarnya
/// (3 damage/detik selama 3 detik, lihat BurnStatus). Hitungan tembakan
/// berlanjut lintas reload dan mulai dari nol lagi setiap run baru karena
/// komponen dipasang ulang oleh WaveBreakerBootstrap.
/// </summary>
public class ScarlettSkill : MonoBehaviour
{
    public const int ShotsPerWave = 3;

    private WeaponController weapon;
    private int shotCount;

    /// <summary>Jumlah tembakan sampai gelombang api berikutnya (1..3).</summary>
    public int ShotsUntilNextWave =>
        weapon != null ? ShotsPerWave - (shotCount % ShotsPerWave) : ShotsPerWave;

    private void Awake()
    {
        // WeaponController menempel di objek senjata (anak dari player),
        // jadi cari di parent dulu lalu di seluruh scene sebagai cadangan.
        weapon = GetComponentInParent<WeaponController>();
        if (weapon == null) weapon = FindAnyObjectByType<WeaponController>();
    }

    private void OnEnable()
    {
        if (weapon != null) weapon.Fired += HandleFired;
    }

    private void OnDisable()
    {
        if (weapon != null) weapon.Fired -= HandleFired;
    }

    private void HandleFired(Vector2 muzzle, Vector2 aim)
    {
        shotCount++;
        if (shotCount < ShotsPerWave) return;

        shotCount = 0;
        FlameWave.Spawn(muzzle, aim);
    }
}
