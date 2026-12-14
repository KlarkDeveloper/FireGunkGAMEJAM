using System.Collections.Generic;
using UnityEngine;

public sealed class UpgradeOption
{
    public UpgradeDefinition Definition { get; }
    public OfferType OfferType { get; }
    public string Id => Definition.Id;
    public string Name { get; }
    public Sprite Icon { get; }
    public UpgradeKind Kind { get; }
    public UpgradeRarity Rarity { get; }

    public string Description { get; }

    public int CurrentLevel { get; }
    public int NextLevel { get; }
    public string CurrentValueText { get; }
    public string NextValueText { get; }

    public IReadOnlyList<StatChange> Changes => changes;

    public float AccumulatedAfter { get; }

    public bool IsResolved { get; private set; }

    public bool IsNew => OfferType == OfferType.Standard && CurrentLevel == 0;

    public bool ReachesMaxLevel => NextLevel >= Definition.MaxLevel;

    private readonly StatChange[] changes;

    public UpgradeOption(UpgradeDefinition definition, OfferType offerType, UpgradeKind kind, string name, Sprite icon,
                         UpgradeRarity rarity, string description, int currentLevel, int nextLevel,
                         string currentValueText, string nextValueText, StatChange[] changes, float accumulatedAfter)
    {
        Definition = definition;
        OfferType = offerType;
        Kind = kind;
        Name = name;
        Icon = icon;
        Rarity = rarity;
        Description = description;
        CurrentLevel = currentLevel;
        NextLevel = nextLevel;
        CurrentValueText = currentValueText;
        NextValueText = nextValueText;
        this.changes = changes ?? new StatChange[0];
        AccumulatedAfter = accumulatedAfter;
    }

    internal void Resolve()
    {
        IsResolved = true;
    }
}
