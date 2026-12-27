using UnityEngine;

/// <summary>
/// Musuh yang bisa dibakar oleh gelombang api Scarlett. Dipasang di semua
/// musuh (Ghost, Spider, HexCaster, Lemgo) supaya FlameWave dan
/// BurnStatus tidak perlu tahu jenis musuhnya.
/// </summary>
public interface IBurnable
{
    /// <summary>Masih hidup (belum masuk state Dead).</summary>
    bool IsAlive { get; }

    /// <summary>Renderer tubuh musuh untuk tint merah lembut saat terbakar.</summary>
    SpriteRenderer BurnRenderer { get; }

    /// <summary>
    /// Menerima damage bakar (tanpa efek flash/stun supaya burn tidak
    /// mengunci musuh). Kematian karena bakar dihitung sebagai kill player
    /// biasa, jadi tetap memicu hook kill Valentine seperti peluru.
    /// Mengembalikan false kalau musuh sudah mati.
    /// </summary>
    bool TakeBurnDamage(int damage);
}
