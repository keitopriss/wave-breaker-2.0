using System.Collections;
using UnityEngine;

/// <summary>
/// Koin yang jatuh dari musuh: terlempar ringan, melayang, lalu tertarik ke
/// player saat masuk radius pickup dan disimpan ke <see cref="CoinWallet"/>.
/// </summary>
public class CoinPickup : MonoBehaviour
{
    [SerializeField, Min(1)] private int value = 1;

    [Header("Gerak")]
    [SerializeField, Min(0f)] private float hopTime = 0.28f;
    [SerializeField, Min(0f)] private float bobAmplitude = 0.05f;
    [SerializeField, Min(0f)] private float bobSpeed = 4f;
    [SerializeField, Min(0f)] private float spinSpeed = 9f;

    [Header("Pickup")]
    [SerializeField, Min(0f)] private float collectDistance = 0.3f;

    [Header("Umur")]
    [SerializeField, Min(1f)] private float lifeTime = 45f;
    [SerializeField, Min(0.05f)] private float fadeTime = 0.3f;

    private SpriteRenderer coinRenderer;
    private Vector3 resting;
    private Vector2 hopVelocity;
    private float hopTimer;
    private float spinPhase;
    private float bobPhase;
    private float age;
    private bool fading;

    public static CoinPickup Spawn(Vector3 position, int amount = 1)
    {
        var go = new GameObject("Coin");
        go.transform.position = position;

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = CoinArt.SharedSprite;
        renderer.sortingOrder = 7;

        var coin = go.AddComponent<CoinPickup>();
        coin.value = Mathf.Max(1, amount);

        Vector2 direction = Random.insideUnitCircle;
        if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
        coin.hopVelocity = direction.normalized * Random.Range(1.2f, 2.2f);

        return coin;
    }

    private void Awake()
    {
        coinRenderer = GetComponent<SpriteRenderer>();
        if (coinRenderer == null) coinRenderer = gameObject.AddComponent<SpriteRenderer>();
        if (coinRenderer.sprite == null) coinRenderer.sprite = CoinArt.SharedSprite;
        coinRenderer.sortingOrder = 7;

        resting = transform.position;
        hopTimer = Mathf.Max(0f, hopTime);
        spinPhase = Random.value * 6.2831853f;
        bobPhase = Random.value * 6.2831853f;
    }

    private void Update()
    {
        if (fading) return;

        age += Time.deltaTime;

        if (age >= lifeTime)
        {
            StartCoroutine(FadeRoutine());
            return;
        }

        Spin();

        if (TryMagnet()) return;

        if (hopTimer > 0f)
        {
            hopTimer = Mathf.Max(0f, hopTimer - Time.deltaTime);
            resting += (Vector3)(hopVelocity * Time.deltaTime);
            hopVelocity *= Mathf.Exp(-6f * Time.deltaTime);
        }

        Vector3 pos = resting;
        pos.y = resting.y + Mathf.Sin(Time.time * bobSpeed + bobPhase) * bobAmplitude;
        transform.position = pos;
    }

    /// <summary>Menarik koin ke player saat masuk radius pickup.</summary>
    private bool TryMagnet()
    {
        var level = PlayerLevel.Instance;
        if (level == null) return false;

        Vector3 target = level.transform.position;
        float radius = Mathf.Max(0.5f, level.PickupRadius);
        float distance = Vector3.Distance(target, transform.position);

        if (distance > radius) return false;

        float pull = 1f - Mathf.Clamp01(distance / radius);
        float speed = Mathf.Lerp(4f, 18f, pull);

        Vector3 pos = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        transform.position = pos;
        resting = pos;

        if (distance <= collectDistance) Collect();

        return true;
    }

    private void Collect()
    {
        var wallet = CoinWallet.Instance;
        if (wallet != null) wallet.Add(value);

        GameAudio.Play("coin_pickup");

        Destroy(gameObject);
    }

    private void Spin()
    {
        spinPhase += Time.deltaTime * Mathf.Max(0f, spinSpeed);
        float squash = 0.25f + 0.75f * Mathf.Abs(Mathf.Cos(spinPhase));
        transform.localScale = new Vector3(squash, 1f, 1f);
    }

    private IEnumerator FadeRoutine()
    {
        fading = true;

        float timer = 0f;
        Color color = coinRenderer != null ? coinRenderer.color : Color.white;
        float startAlpha = color.a;

        while (timer < fadeTime)
        {
            timer += Time.deltaTime;

            if (coinRenderer != null)
            {
                color.a = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(timer / fadeTime));
                coinRenderer.color = color;
            }

            yield return null;
        }

        Destroy(gameObject);
    }
}
