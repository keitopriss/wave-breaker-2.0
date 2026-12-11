/// <summary>
/// Target yang bisa dikejar dan dibunuh oleh arwah hantu karakter Valentine.
/// Dipasang di GraveCrawler dan HexCaster supaya GhostSpirit tidak perlu tahu
/// jenis musuhnya.
/// </summary>
public interface IGhostTarget
{
    /// <summary>Masih hidup dan boleh dikejar.</summary>
    bool IsAlive { get; }

    /// <summary>Boss/mini boss: kebal terhadap satu hit arwah.</summary>
    bool GhostImmune { get; }

    /// <summary>Posisi pusat tubuh untuk titik sentuh arwah.</summary>
    UnityEngine.Vector2 GhostPosition { get; }

    /// <summary>Dibunuh seketika oleh arwah (tidak memicu arwah baru).</summary>
    void TakeGhostHit();
}
