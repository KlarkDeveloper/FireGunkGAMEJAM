using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public abstract class UpgradeDefinition : ScriptableObject
{
    public const int AbsoluteMaxLevel = 99;

    [Header("Identidad")]
    [SerializeField] private string id;
    [SerializeField] private string displayName;
    [SerializeField] private Sprite icon;
    [SerializeField, TextArea] private string description;

    [Header("Aparicion")]
    [SerializeField] private bool enabledInPool = true;
    [SerializeField, Min(0f)] private float weight = 1f;
    [SerializeField] private UpgradeRarity fixedRarity = UpgradeRarity.Common;

    public string Id => id;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public Sprite Icon => icon;
    public string Description => description;
    public bool EnabledInPool => enabledInPool;
    public float Weight => weight;
    public UpgradeRarity FixedRarity => fixedRarity;

    public abstract UpgradeKind Kind { get; }

    public abstract int MaxLevel { get; }

    public virtual bool HasOffer(OfferType type) => type == OfferType.Standard;

    public virtual float GetOfferWeight(OfferType type) => weight;

    public abstract UpgradeOption CreateOffer(PlayerUpgrades player, OfferType type);

    public virtual bool IsAvailable(PlayerUpgrades player) => true;

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString("N");
            EditorUtility.SetDirty(this);
        }
    }

    [ContextMenu("Regenerar ID (solo si duplicaste el asset)")]
    private void RegenerateId()
    {
        id = System.Guid.NewGuid().ToString("N");
        EditorUtility.SetDirty(this);
    }
#endif
}
