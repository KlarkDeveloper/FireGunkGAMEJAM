using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[Serializable]
public class WeaponLevelData
{
    [TextArea] public string description;
    public StatModifier[] statModifiers;
}

[Serializable]
public class WeaponStatUpgrade
{
    public PlayerStat stat = PlayerStat.AttackSpeed;
    public bool enabled = true;
    public ValueFormat format = ValueFormat.Percent;
    public float displayScale = 1f;
    [Min(0.0001f)] public float step = 1f;
    public RarityRangeTable ranges = RarityRangeTable.Create(2f, 4f, 4f, 6f, 6f, 8f, 8f, 10f, 10f, 12f);
    public StatLimit limit = new StatLimit();

    public float Scale => PlayerStatInfo.IsInteger(stat) ? 1f : Mathf.Max(0.0001f, displayScale);
    public float Step => PlayerStatInfo.IsInteger(stat) ? Mathf.Max(1f, step) : Mathf.Max(0.0001f, step);
}

[CreateAssetMenu(fileName = "Weapon_New", menuName = "Upgrades/Weapon")]
public class WeaponDefinition : UpgradeDefinition
{
    [Header("Arma")]
    [SerializeField] private WeaponData weaponData;

    [Header("Al adquirirla: solo se usa el elemento 0 (descripcion y bonos fijos del nivel 1). El nivel del arma lo suben las mejoras de estadisticas.")]
    [SerializeField] private WeaponLevelData[] levels = new WeaponLevelData[1];

    [Header("Mejoras de estadisticas del arma actual")]
    [SerializeField] private bool weaponUpgradesEnabled = true;
    [SerializeField, Min(0f)] private float weaponUpgradeWeight = 1f;
    [SerializeField] private string weaponUpgradeTitle;
    [SerializeField] private Sprite weaponUpgradeIcon;
    [SerializeField] private RarityWeights upgradeRarityWeights = new RarityWeights();
    [SerializeField, Range(0f, 1f)] private float twoStatsChance = 0.15f;
    [SerializeField] private List<WeaponStatUpgrade> statUpgrades = new List<WeaponStatUpgrade>();

    private static readonly float[] rarityBuffer = new float[UpgradeRarityInfo.Count];
    private static readonly List<WeaponStatUpgrade> usableBuffer = new List<WeaponStatUpgrade>(16);
    private static readonly List<StatChange> changeBuffer = new List<StatChange>(2);

    public WeaponData WeaponData => weaponData;
    public override UpgradeKind Kind => UpgradeKind.Weapon;
    public override int MaxLevel => AbsoluteMaxLevel;

    public override bool HasOffer(OfferType type)
    {
        return type == OfferType.Standard || (type == OfferType.WeaponStats && weaponUpgradesEnabled);
    }

    public override float GetOfferWeight(OfferType type)
    {
        return type == OfferType.WeaponStats ? Mathf.Max(0f, weaponUpgradeWeight) : Weight;
    }

    public WeaponLevelData GetLevelData(int level)
    {
        if (levels == null || level < 1 || level > levels.Length) return null;
        return levels[level - 1];
    }

    public override UpgradeOption CreateOffer(PlayerUpgrades player, OfferType type)
    {
        if (player == null) return null;

        switch (type)
        {
            case OfferType.Standard: return CreateStandardOffer(player);
            case OfferType.WeaponStats: return CreateStatOffer(player);
            default: return null;
        }
    }

    public bool CanOfferStatUpgrade(PlayerUpgrades player)
    {
        return weaponUpgradesEnabled && ComputeRarityWeights(player, rarityBuffer) > 0f;
    }


    private UpgradeOption CreateStandardOffer(PlayerUpgrades player)
    {
        int level = player.GetLevel(this);
        if (level >= 1) return null; 

        int next = level + 1;
        WeaponLevelData data = GetLevelData(next);

        changeBuffer.Clear();
        if (data != null && data.statModifiers != null)
        {
            for (int i = 0; i < data.statModifiers.Length; i++)
            {
                StatModifier m = data.statModifiers[i];
                if (m == null || m.value == 0f) continue;
                changeBuffer.Add(new StatChange(m.stat, m.value, 0f, m.value * m.displayScale, m.format));
            }
        }

        string description = level == 0 && !string.IsNullOrEmpty(Description) ? Description : BuildSummary(next);
        string currentText = level <= 0 ? string.Empty : BuildSummary(level);

        return new UpgradeOption(this, OfferType.Standard, UpgradeKind.Weapon, DisplayName, Icon, FixedRarity,
            description, level, next, currentText, BuildSummary(next), changeBuffer.ToArray(), 0f);
    }

    private string BuildSummary(int level)
    {
        WeaponLevelData data = GetLevelData(level);

        if (data != null && !string.IsNullOrEmpty(data.description))
            return data.description;

        if (data != null && data.statModifiers != null && data.statModifiers.Length > 0)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < data.statModifiers.Length; i++)
            {
                if (data.statModifiers[i] == null) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(data.statModifiers[i].ToDisplayString());
            }
            if (sb.Length > 0) return sb.ToString();
        }

        return "Lv " + level;
    }


    private UpgradeOption CreateStatOffer(PlayerUpgrades player)
    {
        if (!weaponUpgradesEnabled) return null;
        if (ComputeRarityWeights(player, rarityBuffer) <= 0f) return null;
        if (!UpgradeRoller.TryPickRarity(rarityBuffer, out UpgradeRarity rarity)) return null;

        usableBuffer.Clear();
        for (int i = 0; i < statUpgrades.Count; i++)
        {
            WeaponStatUpgrade entry = statUpgrades[i];
            if (!IsEntryUsable(player, entry, rarity) || ContainsStat(usableBuffer, entry.stat)) continue;
            usableBuffer.Add(entry);
        }

        if (usableBuffer.Count == 0) return null;

        int wanted = usableBuffer.Count >= 2 && UnityEngine.Random.value < twoStatsChance ? 2 : 1;

        changeBuffer.Clear();
        StringBuilder text = new StringBuilder();

        for (int i = 0; i < usableBuffer.Count && changeBuffer.Count < wanted; i++)
        {
            int pick = UnityEngine.Random.Range(i, usableBuffer.Count);
            WeaponStatUpgrade entry = usableBuffer[pick];
            usableBuffer[pick] = usableBuffer[i];
            usableBuffer[i] = entry;

            float scale = entry.Scale;
            float step = entry.Step;
            float value = UpgradeRoller.RollValue(entry.ranges.Get(rarity), step);

            float headroom = GetHeadroom(player, entry);
            if (!float.IsPositiveInfinity(headroom))
            {
                float maxValue = UpgradeRoller.FloorToStep(headroom * scale, step);
                if (maxValue <= 0f) continue;
                if (value > maxValue) value = maxValue;
            }

            float maxStat = entry.limit.enabled ? entry.limit.maxValue : float.PositiveInfinity;
            changeBuffer.Add(new StatChange(entry.stat, value / scale, 0f, value, entry.format, maxStat));

            if (text.Length > 0) text.Append('\n');
            text.Append(UpgradeFormatter.FormatDelta(entry.stat, value, entry.format));
        }

        if (changeBuffer.Count == 0) return null;

        string title = string.IsNullOrEmpty(weaponUpgradeTitle) ? DisplayName + " Upgrade" : weaponUpgradeTitle;
        Sprite icon = weaponUpgradeIcon != null ? weaponUpgradeIcon : Icon;
        int level = player.GetLevel(this);

        return new UpgradeOption(this, OfferType.WeaponStats, UpgradeKind.WeaponUpgrade, title, icon, rarity,
            text.ToString(), level, level + 1, string.Empty, string.Empty, changeBuffer.ToArray(), 0f);
    }

    private float ComputeRarityWeights(PlayerUpgrades player, float[] buffer)
    {
        float total = 0f;

        for (int i = 0; i < UpgradeRarityInfo.Count; i++)
        {
            UpgradeRarity rarity = (UpgradeRarity)i;
            float weight = Mathf.Max(0f, upgradeRarityWeights.Get(rarity));
            buffer[i] = 0f;

            if (weight <= 0f) continue;

            for (int s = 0; s < statUpgrades.Count; s++)
            {
                if (IsEntryUsable(player, statUpgrades[s], rarity))
                {
                    buffer[i] = weight;
                    total += weight;
                    break;
                }
            }
        }

        return total;
    }

    private bool IsEntryUsable(PlayerUpgrades player, WeaponStatUpgrade entry, UpgradeRarity rarity)
    {
        if (entry == null || !entry.enabled) return false;
        if (!entry.ranges.Get(rarity).enabled) return false;
        if (player.IsWeaponStatBanned(this, entry.stat)) return false;

        return GetHeadroom(player, entry) > 0.0001f;
    }

    //cuanto le falta a la estadistica de ESTA arma para su tope
    private float GetHeadroom(PlayerUpgrades player, WeaponStatUpgrade entry)
    {
        if (!entry.limit.enabled) return float.PositiveInfinity;
        return entry.limit.maxValue - player.GetStatValue(this, entry.stat);
    }

    private static bool ContainsStat(List<WeaponStatUpgrade> list, PlayerStat stat)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].stat == stat) return true;
        }
        return false;
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();

        for (int i = 0; i < statUpgrades.Count; i++)
        {
            for (int j = i + 1; j < statUpgrades.Count; j++)
            {
                if (statUpgrades[i] != null && statUpgrades[j] != null && statUpgrades[i].stat == statUpgrades[j].stat)
                    Debug.LogWarning("[WeaponDefinition] '" + name + "' tiene la estadistica " + statUpgrades[i].stat +
                                     " repetida. Solo se usara la primera.", this);
            }
        }
    }
#endif
}
