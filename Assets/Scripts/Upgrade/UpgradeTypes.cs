using System;
using System.Globalization;
using UnityEngine;

public enum UpgradeKind
{
    Skill,
    Weapon,       // adquirir un arma o subirla de nivel
    WeaponUpgrade // mejora de estadisticas del arma actual
}

public enum OfferType
{
    Standard,    // adquirir / subir de nivel (habilidades y armas)
    WeaponStats  // mejora aleatoria de estadisticas del arma actual
}

public enum ValueFormat
{
    Percent,    // 7 -> "7%"
    Integer,    // 3 -> "3"
    Decimal,    // 1.5 -> "1.5"
    Multiplier  // 1.5 -> "x1.5"
}

public enum ProgressionMode
{
    Linear, // total = valuePerLevel * nivel
    Curve,  // total = curve.Evaluate(nivel)   (eje X = nivel, eje Y = valor total)
    Table   // total = table[nivel - 1]; mas alla de la tabla sigue con el ultimo incremento
}

public static class UpgradeFormatter
{
    public static string Format(float value, ValueFormat format, float displayScale)
    {
        float v = value * displayScale;

        switch (format)
        {
            case ValueFormat.Percent:
                return v.ToString("0.##", CultureInfo.InvariantCulture) + "%";
            case ValueFormat.Integer:
                return Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture);
            case ValueFormat.Multiplier:
                return "x" + v.ToString("0.##", CultureInfo.InvariantCulture);
            default:
                return v.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }

    public static string FormatDelta(PlayerStat stat, float displayDelta, ValueFormat format)
    {
        string sign = displayDelta >= 0f ? "+" : "-";
        return PlayerStatInfo.GetDisplayName(stat) + " " + sign + Format(Mathf.Abs(displayDelta), format, 1f);
    }
}

[Serializable]
public class StatLimit
{
    public bool enabled;
    [Tooltip("Valor maximo que puede tener el stat en PlayerInventory.")]
    public float maxValue = 10f;

    public float GetHeadroom(PlayerInventory inventory, PlayerStat stat)
    {
        if (!enabled || inventory == null) return float.PositiveInfinity;
        return maxValue - inventory.GetStat(stat);
    }
}

public sealed class StatChange
{
    public PlayerStat Stat { get; }
    public float StatDelta { get; }
    public float DisplayBefore { get; }
    public float DisplayAfter { get; }
    public ValueFormat Format { get; }
    public float MaxStatValue { get; }

    public float DisplayDelta => DisplayAfter - DisplayBefore;

    public StatChange(PlayerStat stat, float statDelta, float displayBefore, float displayAfter, ValueFormat format,
                      float maxStatValue = float.PositiveInfinity)
    {
        Stat = stat;
        StatDelta = statDelta;
        DisplayBefore = displayBefore;
        DisplayAfter = displayAfter;
        Format = format;
        MaxStatValue = maxStatValue;
    }
}

[Serializable]
public class StatModifier
{
    public PlayerStat stat;
    public float value = 1f;
    public ValueFormat format = ValueFormat.Integer;
    public float displayScale = 1f;

    public string ToDisplayString()
    {
        return UpgradeFormatter.FormatDelta(stat, value * displayScale, format);
    }
}
