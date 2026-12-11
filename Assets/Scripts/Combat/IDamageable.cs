/// <summary>
/// Sesuatu yang bisa menerima damage, mis. target dummy dan musuh.
/// Dipakai peluru supaya tidak perlu tahu jenis targetnya.
/// </summary>
public interface IDamageable
{
    void TakeHit(int damage);
}
