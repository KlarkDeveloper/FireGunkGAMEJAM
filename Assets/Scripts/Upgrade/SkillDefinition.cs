using UnityEngine;

public enum SkillValueMode
{
    Fixed,         
    RandomByRarity 
}

[CreateAssetMenu(fileName = "Skill_New", menuName = "Upgrades/Skill")]
public class SkillDefinition : UpgradeDefinition
{
    [Header("Stat de PlayerInventory que modifica")]
    [SerializeField] private PlayerStat stat;

    [Header("Nivel maximo")]
    [SerializeField, Range(1, AbsoluteMaxLevel)] private int maxLevel = AbsoluteMaxLevel;

    [Header("Tipo de mejora")]
    [SerializeField] private SkillValueMode valueMode = SkillValueMode.RandomByRarity;

    [Header("Aleatorio por rareza")]
    [SerializeField] private RarityWeights rarityWeights = new RarityWeights();
    [SerializeField] private RarityRangeTable ranges = new RarityRangeTable();
    [SerializeField, Min(0.0001f)] private float rollStep = 1f;

    [Header("Valores fijos")]
    [SerializeField] private ProgressionMode progression = ProgressionMode.Linear;
    [SerializeField] private float valuePerLevel = 1f;
    [SerializeField] private AnimationCurve curve = AnimationCurve.Linear(0f, 0f, AbsoluteMaxLevel, AbsoluteMaxLevel);
    [SerializeField] private float[] table;

    [Header("Como se muestra en la UI")]
    [SerializeField] private ValueFormat format = ValueFormat.Percent;
    [SerializeField] private float displayScale = 1f;

    [Header("Limite del stat (opcional)")]
    [SerializeField] private StatLimit limit = new StatLimit();

    private static readonly float[] weightBuffer = new float[UpgradeRarityInfo.Count];

    public PlayerStat Stat => stat;
    public SkillValueMode ValueMode => valueMode;
    public override UpgradeKind Kind => UpgradeKind.Skill;
    public override int MaxLevel => Mathf.Clamp(maxLevel, 1, AbsoluteMaxLevel);

    private float Scale => PlayerStatInfo.IsInteger(stat) ? 1f : Mathf.Max(0.0001f, displayScale);
    private float Step => PlayerStatInfo.IsInteger(stat) ? Mathf.Max(1f, rollStep) : Mathf.Max(0.0001f, rollStep);

    public override bool IsAvailable(PlayerUpgrades player)
    {
        if (PlayerStatInfo.IsWeaponScoped(stat)) return false;
        if (valueMode == SkillValueMode.RandomByRarity && !HasAnyRarity()) return false;

        PlayerInventory inventory = player != null ? player.Inventory : null;
        return limit.GetHeadroom(inventory, stat) > 0.0001f;
    }

    public override UpgradeOption CreateOffer(PlayerUpgrades player, OfferType type)
    {
        if (type != OfferType.Standard || player == null) return null;

        int level = player.GetLevel(this);
        if (level >= MaxLevel) return null;

        float before = player.GetAccumulated(this);
        float scale = Scale;
        float step = Step;

        UpgradeRarity rarity;
        float delta;

        if (valueMode == SkillValueMode.RandomByRarity)
        {
            if (!TryPickRarity(out rarity)) return null;
            delta = UpgradeRoller.RollValue(ranges.Get(rarity), step);
        }
        else
        {
            rarity = FixedRarity;
            delta = TotalDisplay(level + 1) - TotalDisplay(level);
        }

        float headroom = limit.GetHeadroom(player.Inventory, stat);
        if (!float.IsPositiveInfinity(headroom))
        {
            float maxDelta = UpgradeRoller.FloorToStep(headroom * scale, step);
            if (maxDelta <= 0f) return null;
            if (delta > maxDelta) delta = maxDelta;
        }

        float after = UpgradeRoller.Clean(before + delta);
        float maxStat = limit.enabled ? limit.maxValue : float.PositiveInfinity;

        StatChange change = new StatChange(stat, delta / scale, before, after, format, maxStat);
        string currentText = UpgradeFormatter.Format(before, format, 1f);
        string nextText = UpgradeFormatter.Format(after, format, 1f);

        return new UpgradeOption(this, OfferType.Standard, UpgradeKind.Skill, DisplayName, Icon, rarity,
            currentText + " > " + nextText, level, level + 1, currentText, nextText,
            new[] { change }, after);
    }

    private bool HasAnyRarity()
    {
        for (int i = 0; i < UpgradeRarityInfo.Count; i++)
        {
            UpgradeRarity r = (UpgradeRarity)i;
            if (rarityWeights.Get(r) > 0f && ranges.Get(r).enabled) return true;
        }
        return false;
    }

    private bool TryPickRarity(out UpgradeRarity rarity)
    {
        for (int i = 0; i < UpgradeRarityInfo.Count; i++)
        {
            UpgradeRarity r = (UpgradeRarity)i;
            weightBuffer[i] = ranges.Get(r).enabled ? rarityWeights.Get(r) : 0f;
        }
        return UpgradeRoller.TryPickRarity(weightBuffer, out rarity);
    }

    public float GetTotalValue(int level)
    {
        if (level <= 0) return 0f;
        level = Mathf.Min(level, MaxLevel);

        switch (progression)
        {
            case ProgressionMode.Curve:
                return curve != null ? curve.Evaluate(level) : 0f;
            case ProgressionMode.Table:
                return EvaluateTable(level);
            default:
                return valuePerLevel * level;
        }
    }

    private float TotalDisplay(int level)
    {
        float total = GetTotalValue(level);
        return PlayerStatInfo.IsInteger(stat) ? Mathf.Round(total) : UpgradeRoller.Clean(total * Scale);
    }

    private float EvaluateTable(int level)
    {
        if (table == null || table.Length == 0) return 0f;

        int last = table.Length - 1;
        if (level - 1 <= last) return table[level - 1];

        float previous = last > 0 ? table[last - 1] : 0f;
        float step = table[last] - previous;
        return table[last] + step * (level - 1 - last);
    }
}
