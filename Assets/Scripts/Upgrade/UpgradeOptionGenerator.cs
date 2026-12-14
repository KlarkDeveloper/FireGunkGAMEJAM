using System.Collections.Generic;
using UnityEngine;

public sealed class UpgradeOptionGenerator
{
    private struct Candidate
    {
        public UpgradeDefinition Definition;
        public OfferType Type;
        public float Weight;
    }

    private readonly UpgradeCatalog catalog;
    private readonly PlayerUpgrades player;
    private readonly List<Candidate> pool = new List<Candidate>(16);

    public UpgradeOptionGenerator(UpgradeCatalog catalog, PlayerUpgrades player)
    {
        this.catalog = catalog;
        this.player = player;
    }

    public void Generate(int count, List<UpgradeOption> result)
    {
        result.Clear();
        pool.Clear();

        IReadOnlyList<UpgradeDefinition> definitions = catalog.Definitions;
        for (int i = 0; i < definitions.Count; i++)
        {
            AddCandidate(definitions[i], OfferType.Standard);
            AddCandidate(definitions[i], OfferType.WeaponStats);
        }

        while (pool.Count > 0 && result.Count < count)
        {
            int index = PickWeightedIndex();
            Candidate chosen = pool[index];
            pool[index] = pool[pool.Count - 1]; 
            pool.RemoveAt(pool.Count - 1);

            UpgradeOption option = chosen.Definition.CreateOffer(player, chosen.Type);
            if (option != null) result.Add(option); 
        }
    }

    private void AddCandidate(UpgradeDefinition definition, OfferType type)
    {
        if (definition == null || !definition.HasOffer(type) || !player.CanOffer(definition, type)) return;

        pool.Add(new Candidate
        {
            Definition = definition,
            Type = type,
            Weight = Mathf.Max(0f, definition.GetOfferWeight(type))
        });
    }

    private int PickWeightedIndex()
    {
        float total = 0f;
        for (int i = 0; i < pool.Count; i++)
            total += pool[i].Weight;

        if (total <= 0f) return Random.Range(0, pool.Count);

        float roll = Random.value * total;
        float accumulated = 0f;

        for (int i = 0; i < pool.Count; i++)
        {
            accumulated += pool[i].Weight;
            if (roll < accumulated) return i;
        }

        return pool.Count - 1; 
    }
}
