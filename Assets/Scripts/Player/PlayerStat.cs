public enum PlayerStat
{
    MaxHp,
    HpRegen,
    Shield,
    LifeSteal,
    DamageMultiplier,
    CritChance,
    CritDamage,
    ProjectileCount,
    ProjectileBounces,
    ProjectileSpeed,
    ExtraJumps,
    Luck,
    Difficulty,
    PickupRange,
    XpGain,
    GoldGain,
    MoveSpeed,
    AttackSpeed,   // % velocidad de ataque del arma (100 = normal)
    ReloadSpeed,   // % velocidad de recarga (100 = normal)
    WeaponRange,   // % alcance del arma (100 = normal)
    Knockback,     // % empuje a los enemigos (100 = normal)
    WeaponDamage,     // % de daño extra, SOLO del arma que lo recibe
    WeaponCritChance, // puntos de % de probabilidad de critico, SOLO de esa arma
    WeaponCritDamage  // puntos de % extra al multiplicador critico, SOLO de esa arma
}

public static class PlayerStatInfo
{
    public static bool IsInteger(PlayerStat stat)
    {
        switch (stat)
        {
            case PlayerStat.DamageMultiplier:
            case PlayerStat.CritDamage:
            case PlayerStat.PickupRange:
            case PlayerStat.XpGain:
            case PlayerStat.GoldGain:
            case PlayerStat.MoveSpeed:
                return false;
            default:
                return true;
        }
    }

    public static bool IsWeaponScoped(PlayerStat stat)
    {
        return stat == PlayerStat.WeaponDamage || stat == PlayerStat.WeaponCritChance || stat == PlayerStat.WeaponCritDamage;
    }

    public static string GetDisplayName(PlayerStat stat)
    {
        switch (stat)
        {
            case PlayerStat.MaxHp: return "Max HP";
            case PlayerStat.HpRegen: return "HP Regen";
            case PlayerStat.Shield: return "Shield";
            case PlayerStat.LifeSteal: return "Life Steal";
            case PlayerStat.DamageMultiplier: return "Damage";
            case PlayerStat.CritChance: return "Crit Chance";
            case PlayerStat.CritDamage: return "Crit Damage";
            case PlayerStat.ProjectileCount: return "Projectiles";
            case PlayerStat.ProjectileBounces: return "Bounces";
            case PlayerStat.ProjectileSpeed: return "Projectile Speed";
            case PlayerStat.ExtraJumps: return "Extra Jumps";
            case PlayerStat.Luck: return "Luck";
            case PlayerStat.Difficulty: return "Difficulty";
            case PlayerStat.PickupRange: return "Pickup Range";
            case PlayerStat.XpGain: return "XP Gain";
            case PlayerStat.GoldGain: return "Gold Gain";
            case PlayerStat.MoveSpeed: return "Move Speed";
            case PlayerStat.AttackSpeed: return "Attack Speed";
            case PlayerStat.ReloadSpeed: return "Reload Speed";
            case PlayerStat.WeaponRange: return "Range";
            case PlayerStat.Knockback: return "Knockback";
            case PlayerStat.WeaponDamage: return "Weapon Damage";
            case PlayerStat.WeaponCritChance: return "Critical Chance";
            case PlayerStat.WeaponCritDamage: return "Critical Damage";
            default: return stat.ToString();
        }
    }
}
