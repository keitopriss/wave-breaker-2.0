using System.Collections.Generic;
using UnityEngine;

public enum UpgradeIcon
{
    Damage,
    FireRate,
    MoveSpeed,
    MaxHealth,
    Magazine,
    Reload,
    BulletSpeed,
    Pickup
}

/// <summary>Satu kartu upgrade yang bisa dipilih saat level up.</summary>
public sealed class UpgradeOption
{
    public readonly string Id;
    public readonly string Name;
    public readonly string Effect;
    public readonly UpgradeIcon Icon;

    public UpgradeOption(string id, string name, string effect, UpgradeIcon icon)
    {
        Id = id;
        Name = name;
        Effect = effect;
        Icon = icon;
    }
}

/// <summary>
/// Kumpulan upgrade gaya 20 Minutes Till Dawn: 3 kartu acak tiap level up.
/// </summary>
public static class UpgradeLibrary
{
    private static readonly UpgradeOption[] Options =
    {
        new UpgradeOption("damage", "DAMAGE", "+1", UpgradeIcon.Damage),
        new UpgradeOption("firerate", "FIRE RATE", "+12%", UpgradeIcon.FireRate),
        new UpgradeOption("movespeed", "MOVE SPEED", "+8%", UpgradeIcon.MoveSpeed),
        new UpgradeOption("maxhp", "MAX HP", "+20", UpgradeIcon.MaxHealth),
        new UpgradeOption("magazine", "MAGAZINE", "+1", UpgradeIcon.Magazine),
        new UpgradeOption("reload", "RELOAD", "-15%", UpgradeIcon.Reload),
        new UpgradeOption("bulletspeed", "BULLET SPEED", "+15%", UpgradeIcon.BulletSpeed),
        new UpgradeOption("pickup", "PICKUP", "+30%", UpgradeIcon.Pickup)
    };

    private static readonly List<UpgradeOption> Buffer = new List<UpgradeOption>(Options.Length);

    /// <summary>Semua kartu yang tersedia (dipakai menu buff / tooltip).</summary>
    public static IReadOnlyList<UpgradeOption> All => Options;

    public static UpgradeOption GetById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        for (int i = 0; i < Options.Length; i++)
        {
            if (Options[i].Id == id) return Options[i];
        }

        return null;
    }

    public static UpgradeOption[] RollThree()
    {
        Buffer.Clear();
        Buffer.AddRange(Options);

        // Fisher-Yates supaya pilihan benar-benar acak.
        for (int i = Buffer.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (Buffer[i], Buffer[j]) = (Buffer[j], Buffer[i]);
        }

        var result = new UpgradeOption[3];
        for (int i = 0; i < result.Length; i++)
            result[i] = Buffer[i];

        return result;
    }

    public static void Apply(UpgradeOption option, PlayerLevel level)
    {
        if (option == null || level == null) return;

        var health = level.Health;
        var movement = level.Movement;
        var weapon = level.Weapon;

        switch (option.Id)
        {
            case "damage":
                weapon?.AddDamage(1);
                break;

            case "firerate":
                weapon?.MultiplyFireCooldown(0.88f);
                break;

            case "movespeed":
                movement?.MultiplyMoveSpeed(1.08f);
                break;

            case "maxhp":
                health?.AddMaxHealth(20f, true);
                break;

            case "magazine":
                weapon?.AddMagazine(1);
                break;

            case "reload":
                weapon?.MultiplyReloadTime(0.85f);
                break;

            case "bulletspeed":
                weapon?.MultiplyBulletSpeed(1.15f);
                break;

            case "pickup":
                level.MultiplyPickupRadius(1.3f);
                break;
        }

        Debug.Log("[Upgrade] Dipilih: " + option.Name + " " + option.Effect);
    }
}
