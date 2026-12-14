using System;
using UnityEngine;

public enum UpgradeRarity
{
    Common,
    Uncommon,
    Rare,
    Epic,
    Legendary
}

public static class UpgradeRarityInfo
{
    public const int Count = 5;

    public static string GetName(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Common: return "COMMON";
            case UpgradeRarity.Uncommon: return "UNCOMMON";
            case UpgradeRarity.Rare: return "RARE";
            case UpgradeRarity.Epic: return "EPIC";
            case UpgradeRarity.Legendary: return "LEGENDARY";
            default: return rarity.ToString().ToUpperInvariant();
        }
    }
}

[Serializable]
public class RarityWeights
{
    [Min(0f)] public float common = 60f;
    [Min(0f)] public float uncommon = 25f;
    [Min(0f)] public float rare = 10f;
    [Min(0f)] public float epic = 4f;
    [Min(0f)] public float legendary = 1f;

    public float Get(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Common: return common;
            case UpgradeRarity.Uncommon: return uncommon;
            case UpgradeRarity.Rare: return rare;
            case UpgradeRarity.Epic: return epic;
            default: return legendary;
        }
    }
}

[Serializable]
public class RarityRange
{
    public bool enabled = true;
    public float min;
    public float max;

    public RarityRange() { }

    public RarityRange(float min, float max)
    {
        this.min = min;
        this.max = max;
    }
}

[Serializable]
public class RarityRangeTable
{
    public RarityRange common = new RarityRange(2f, 5f);
    public RarityRange uncommon = new RarityRange(5f, 9f);
    public RarityRange rare = new RarityRange(9f, 14f);
    public RarityRange epic = new RarityRange(14f, 20f);
    public RarityRange legendary = new RarityRange(20f, 30f);

    private static readonly RarityRange Disabled = new RarityRange { enabled = false };

    public static RarityRangeTable Create(float cMin, float cMax, float uMin, float uMax, float rMin, float rMax,
                                          float eMin, float eMax, float lMin, float lMax)
    {
        return new RarityRangeTable
        {
            common = new RarityRange(cMin, cMax),
            uncommon = new RarityRange(uMin, uMax),
            rare = new RarityRange(rMin, rMax),
            epic = new RarityRange(eMin, eMax),
            legendary = new RarityRange(lMin, lMax)
        };
    }

    public RarityRange Get(UpgradeRarity rarity)
    {
        RarityRange range;
        switch (rarity)
        {
            case UpgradeRarity.Common: range = common; break;
            case UpgradeRarity.Uncommon: range = uncommon; break;
            case UpgradeRarity.Rare: range = rare; break;
            case UpgradeRarity.Epic: range = epic; break;
            default: range = legendary; break;
        }
        return range ?? Disabled; //por si Unity dejo algun rango sin crear
    }
}

public static class UpgradeRoller
{
    public static bool TryPickRarity(float[] weights, out UpgradeRarity rarity)
    {
        rarity = UpgradeRarity.Common;

        float total = 0f;
        for (int i = 0; i < weights.Length; i++)
            total += Mathf.Max(0f, weights[i]);

        if (total <= 0f) return false;

        float roll = UnityEngine.Random.value * total;
        float accumulated = 0f;
        int last = -1;

        for (int i = 0; i < weights.Length; i++)
        {
            float w = Mathf.Max(0f, weights[i]);
            if (w <= 0f) continue;

            last = i;
            accumulated += w;
            if (roll < accumulated)
            {
                rarity = (UpgradeRarity)i;
                return true;
            }
        }

        rarity = (UpgradeRarity)last;
        return true;
    }

    public static float RollValue(RarityRange range, float step)
    {
        step = Mathf.Max(step, 0.0001f);
        float min = Mathf.Min(range.min, range.max);
        float max = Mathf.Max(range.min, range.max);

        int low = Mathf.CeilToInt(min / step - 0.0001f);
        int high = Mathf.FloorToInt(max / step + 0.0001f);

        if (high < low) return Snap((min + max) * 0.5f, step);

        return Snap(UnityEngine.Random.Range(low, high + 1) * step, step);
    }

    public static float Snap(float value, float step)
    {
        step = Mathf.Max(step, 0.0001f);
        return Clean((float)(Math.Round(value / step, MidpointRounding.AwayFromZero) * step));
    }

    public static float FloorToStep(float value, float step)
    {
        step = Mathf.Max(step, 0.0001f);
        return Clean((float)(Math.Floor(value / step + 0.0001) * step));
    }

    public static float Clean(float value)
    {
        return (float)Math.Round(value, 4, MidpointRounding.AwayFromZero);
    }
}
