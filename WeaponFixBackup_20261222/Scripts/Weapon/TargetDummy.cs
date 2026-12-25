using System.Collections;
using UnityEngine;

/// <summary>
/// Target uji tembak sederhana: punya HP, berkedip saat kena, lalu respawn.
/// </summary>
public class TargetDummy : MonoBehaviour, IDamageable
{
    [SerializeField, Min(1)] private int maxHealth = 3;
    [SerializeField, Min(0f)] private float flashTime = 0.08f;
    [SerializeField, Min(0f)] private float respawnDelay = 2f;

    private SpriteRenderer spriteRenderer;
    private Collider2D bodyCollider;
    private int health;
    private bool isDown;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        bodyCollider = GetComponent<Collider2D>();
        health = maxHealth;
    }

    public void Hit()
    {
        Hit(1);
    }

    public void Hit(int damage)
    {
        if (isDown) return;

        health -= Mathf.Max(1, damage);
        StopAllCoroutines();
        StartCoroutine(FlashRoutine());

        if (health <= 0)
        {
            RunProgress.NotifyKill();
            SpawnOrbs();
            StartCoroutine(RespawnRoutine());
        }
    }

    /// <summary>Implementasi IDamageable supaya bisa ditembak peluru.</summary>
    public void TakeHit(int damage)
    {
        Hit(damage);
    }

    private void SpawnOrbs()
    {
        for (int i = 0; i < 2; i++)
        {
            Vector3 offset = Random.insideUnitCircle * 0.35f;
            XpOrb.Spawn(transform.position + offset + new Vector3(0f, 0.25f, 0f), 1);
        }
    }

    private IEnumerator FlashRoutine()
    {
        if (spriteRenderer == null) yield break;

        Color original = spriteRenderer.color;
        spriteRenderer.color = Color.white;
        yield return new WaitForSeconds(flashTime);
        spriteRenderer.color = original;
    }

    private IEnumerator RespawnRoutine()
    {
        isDown = true;

        if (spriteRenderer != null) spriteRenderer.enabled = false;
        if (bodyCollider != null) bodyCollider.enabled = false;

        yield return new WaitForSeconds(respawnDelay);

        health = maxHealth;
        isDown = false;

        if (spriteRenderer != null) spriteRenderer.enabled = true;
        if (bodyCollider != null) bodyCollider.enabled = true;
    }
}
