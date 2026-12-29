using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public class SniperFakeTarget : MonoBehaviour, IDamageable
{
    public int Hits;
    public int LastDamage;

    public void TakeHit(int damage)
    {
        Hits++;
        LastDamage = damage;
    }
}

public static class SniperSmokeTest
{
    private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    private static int failures;

    private static void Check(bool ok, string message)
    {
        if (ok) Debug.Log("[SniperSmokeTest] OK: " + message);
        else
        {
            failures++;
            Debug.LogError("[SniperSmokeTest] FAIL: " + message);
        }
    }

    public static void RunBatch()
    {
        failures = 0;
        var created = new List<UnityEngine.Object>();
        try
        {
            TestSprites();
            TestLoadoutStats(created);
            TestBulletPierce(created);
            TestMenuData(created);
            TestUnlockAndSound(created);
        }
        catch (Exception error)
        {
            failures++;
            Debug.LogError("[SniperSmokeTest] EXCEPTION: " + error);
        }
        finally
        {
            foreach (var obj in created)
            {
                if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        Debug.Log("[SniperSmokeTest] DONE failures=" + failures);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    private static void TestSprites()
    {
        foreach (string name in new[] { "sniper_side", "sniper_diag_up", "sniper_diag_down" })
        {
            Sprite sprite = Resources.Load<Sprite>("Weapon/" + name);
            Check(sprite != null, "sprite " + name + " termuat");
            if (sprite == null) continue;

            Check(Mathf.Abs(sprite.rect.width - 40f) < 0.01f && Mathf.Abs(sprite.rect.height - 24f) < 0.01f,
                name + " ukuran 40x24 (dapat " + sprite.rect.width + "x" + sprite.rect.height + ")");
            Check(Mathf.Abs(sprite.pixelsPerUnit - 16f) < 0.01f,
                name + " PPU 16 (dapat " + sprite.pixelsPerUnit + ")");
            Check(Mathf.Abs(sprite.pivot.x - 6f) < 0.6f && Mathf.Abs(sprite.pivot.y - 10f) < 0.6f,
                name + " pivot gagang (6,10) (dapat " + sprite.pivot + ")");
        }

        Sprite side = Resources.Load<Sprite>("Weapon/sniper_side");
        if (side != null)
        {
            Color32[] px = side.texture.GetPixels32();
            int opaque = px.Count(p => p.a > 200);
            Check(opaque > 150, "sprite sniper punya isi terlihat (" + opaque + " px opak)");
        }
    }

    private static void TestLoadoutStats(List<UnityEngine.Object> created)
    {
        var go = new GameObject("SmokeWeaponController");
        created.Add(go);
        var weapon = go.AddComponent<WeaponController>();

        weapon.ApplyLoadout(3);

        Check(weapon.CurrentWeaponIndex == 3, "CurrentWeaponIndex = 3");
        Check(weapon.BulletDamage == 5, "bulletDamage = 5 (dapat " + weapon.BulletDamage + ")");
        Check(Mathf.Abs(weapon.FireCooldown - 1.1f) < 0.001f,
            "fireCooldown = 1.1 (dapat " + weapon.FireCooldown + ")");
        Check(weapon.MagazineSize == 4, "magazineSize = 4 (dapat " + weapon.MagazineSize + ")");
        Check(weapon.CurrentAmmo == 4, "currentAmmo terisi penuh 4");
        Check(weapon.SideSprite != null && weapon.SideSprite.name == "sniper_side",
            "sprite terpasang sniper_side (dapat " + (weapon.SideSprite != null ? weapon.SideSprite.name : "null") + ")");

        FieldInfo reloadField = typeof(WeaponController).GetField("reloadTime", PrivateInstance);
        Check(Mathf.Abs((float)reloadField.GetValue(weapon) - 2.2f) < 0.001f, "reloadTime = 2.2");
        FieldInfo speedField = typeof(WeaponController).GetField("bulletSpeed", PrivateInstance);
        Check(Mathf.Abs((float)speedField.GetValue(weapon) - 22f) < 0.001f, "bulletSpeed = 22");
    }

    private static SniperFakeTarget MakeTarget(List<UnityEngine.Object> created, string name)
    {
        var go = new GameObject(name);
        created.Add(go);
        go.AddComponent<CircleCollider2D>();
        return go.AddComponent<SniperFakeTarget>();
    }

    private static void TestBulletPierce(List<UnityEngine.Object> created)
    {
        MethodInfo trigger = typeof(Bullet).GetMethod("OnTriggerEnter2D", PrivateInstance);

        var bulletGo = new GameObject("SmokeBulletPierce");
        created.Add(bulletGo);
        var bullet = bulletGo.AddComponent<Bullet>();
        bullet.Initialize(Vector2.right, 22f, 5, true);

        var targetA = MakeTarget(created, "SmokeTargetA");
        var targetB = MakeTarget(created, "SmokeTargetB");

        trigger.Invoke(bullet, new object[] { targetA.GetComponent<Collider2D>() });
        Check(targetA.Hits == 1 && targetA.LastDamage == 5,
            "pierce: musuh A kena 1x damage 5 (hits=" + targetA.Hits + ")");

        trigger.Invoke(bullet, new object[] { targetA.GetComponent<Collider2D>() });
        Check(targetA.Hits == 1, "pierce: musuh A tidak kena dua kali oleh peluru yang sama");

        trigger.Invoke(bullet, new object[] { targetB.GetComponent<Collider2D>() });
        Check(targetB.Hits == 1 && targetB.LastDamage == 5,
            "pierce: musuh B di belakangnya ikut kena (hits=" + targetB.Hits + ")");

        Check(bulletGo != null, "pierce: peluru belum hancur setelah menembus dua musuh");

        var plainGo = new GameObject("SmokeBulletPlain");
        created.Add(plainGo);
        var plain = plainGo.AddComponent<Bullet>();
        plain.Initialize(Vector2.right, 12f, 1);
        var targetC = MakeTarget(created, "SmokeTargetC");
        trigger.Invoke(plain, new object[] { targetC.GetComponent<Collider2D>() });
        Check(targetC.Hits == 1, "non-pierce: musuh tetap kena 1x seperti biasa");
    }

    private static void TestMenuData(List<UnityEngine.Object> created)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        string[] names = (string[])typeof(MainMenuUI).GetField("WeaponNames", flags).GetValue(null);
        int[] prices = (int[])typeof(MainMenuUI).GetField("WeaponPrices", flags).GetValue(null);
        string[][] info = (string[][])typeof(MainMenuUI).GetField("WeaponInfo", flags).GetValue(null);

        Check(names.Length == 4 && names[3] == "SNIPER",
            "WeaponNames ke-4 SNIPER (dapat " + string.Join(",", names) + ")");
        Check(prices.Length == 4 && prices[3] == 2000, "harga sniper 2000");
        Check(info.Length == 4 && info[3].Length >= 5 && info[3][4].Contains("MENEMBUS"),
            "info sniper memuat trait MENEMBUS");

        string[] hudNames = (string[])typeof(AmmoHud).GetField("WeaponNames", flags).GetValue(null);
        Check(hudNames.Length == 4 && hudNames[3] == "SNIPER", "AmmoHud mengenal SNIPER");

        var go = new GameObject("SmokeMainMenuSniper");
        created.Add(go);
        var menu = go.AddComponent<MainMenuUI>();
        typeof(MainMenuSceneSetup).GetMethod("AssignPortrait", PrivateStatic)
            .Invoke(null, new object[] { menu });
        typeof(MainMenuUI).GetMethod("Awake", PrivateInstance).Invoke(menu, null);

        MethodInfo spriteFor = typeof(MainMenuUI).GetMethod("WeaponSpriteFor", PrivateInstance);
        var sprite = spriteFor.Invoke(menu, new object[] { 3 }) as Sprite;
        Check(sprite != null && sprite.name == "sniper_side",
            "menu WeaponSpriteFor(3) = sniper_side (dapat " + (sprite != null ? sprite.name : "null") + ")");
        var rifle = spriteFor.Invoke(menu, new object[] { 2 }) as Sprite;
        Check(rifle != null && rifle.name == "rifle_side", "menu WeaponSpriteFor(2) tetap rifle_side");
    }

    private static void TestUnlockAndSound(List<UnityEngine.Object> created)
    {
        PlayerPrefs.DeleteKey("wavebreaker.unlock.weapon3");
        Check(!PlayerUnlocks.IsWeaponUnlocked(3), "sniper terkunci sebelum dibeli");

        PlayerUnlocks.UnlockWeapon(3);
        Check(PlayerUnlocks.IsWeaponUnlocked(3), "UnlockWeapon(3) membuka sniper");
        PlayerPrefs.DeleteKey("wavebreaker.unlock.weapon3");
        PlayerPrefs.Save();

        GameAudio.Play("shoot_sniper");
        Check(GameAudio.Instance != null && GameAudio.Instance.HasClip("shoot_sniper"),
            "clip shoot_sniper tersedia di GameAudio");
    }
}
