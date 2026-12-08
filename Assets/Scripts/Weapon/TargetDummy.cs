using System.Collections;
using UnityEngine;

/// <summary>
/// Target uji tembak sederhana: punya HP, berkedip saat kena, lalu respawn.
/// </summary>
public class TargetDummy : MonoBehaviour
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
        if (isDown) return;

        health--;
        StopAllCoroutines();
        StartCoroutine(FlashRoutine());

        if (health <= 0)
            StartCoroutine(RespawnRoutine());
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
