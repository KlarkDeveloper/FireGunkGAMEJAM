using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerUpgrades : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private PlayerInventory inventory;
    [Tooltip("Tu WeaponController. Se usa para saber que arma esta equipada DE VERDAD: no ofrecerla como compra y aplicar " +
             "los bonos del arma correcta. Si lo dejas vacio se busca solo.")]
    [SerializeField] private WeaponController weaponController;

    [Header("Limites (elementos DIFERENTES, no niveles)")]
    [SerializeField, Min(0)] private int maxSkills = 4;
    [Tooltip("Armas que se pueden ADQUIRIR desde el menu. El arma inicial no cuenta.")]
    [SerializeField, Min(0)] private int maxWeapons = 1;

    private sealed class State
    {
        public int Level;
        public float Accumulated;
    }

    private static readonly PlayerStat[] WeaponScopedStats =
    {
        PlayerStat.WeaponDamage, PlayerStat.WeaponCritChance, PlayerStat.WeaponCritDamage
    };

    private readonly Dictionary<string, State> states = new Dictionary<string, State>();
    private readonly List<SkillDefinition> ownedSkills = new List<SkillDefinition>();
    private readonly List<WeaponDefinition> ownedWeapons = new List<WeaponDefinition>();
    private readonly HashSet<string> startingWeaponIds = new HashSet<string>();
    private readonly HashSet<string> banned = new HashSet<string>();
    private readonly HashSet<(string weaponId, PlayerStat stat)> bannedWeaponStats = new HashSet<(string, PlayerStat)>();
    private readonly Dictionary<string, Dictionary<PlayerStat, float>> weaponBonuses = new Dictionary<string, Dictionary<PlayerStat, float>>();

    private WeaponData lastEquippedData;
    private bool equippedSynced;

    public event Action<UpgradeDefinition> UpgradeAcquired;
   
    public event Action<UpgradeDefinition, int, int> UpgradeLevelChanged;
    public event Action<WeaponDefinition, UpgradeOption> WeaponUpgradeApplied;
    public event Action<UpgradeDefinition> UpgradeBanned;
    public event Action<WeaponDefinition, PlayerStat> WeaponStatBanned;

    public PlayerInventory Inventory => inventory;
    public IReadOnlyList<SkillDefinition> OwnedSkills => ownedSkills;
    public IReadOnlyList<WeaponDefinition> OwnedWeapons => ownedWeapons;
    public int MaxSkills => maxSkills;
    public int MaxWeapons => maxWeapons;

    public WeaponDefinition CurrentWeapon
    {
        get
        {
            if (ownedWeapons.Count == 0) return null;
            if (weaponController == null) return ownedWeapons[0];

            WeaponData equipped = weaponController.currentWeapon;
            for (int i = 0; i < ownedWeapons.Count; i++)
            {
                if (ownedWeapons[i].WeaponData == equipped) return ownedWeapons[i];
            }
            return null;
        }
    }

    private void Awake()
    {
        if (inventory == null) inventory = FindObjectOfType<PlayerInventory>();
        if (weaponController == null) weaponController = FindObjectOfType<WeaponController>();
    }

    private void Update()
    {
        if (weaponController == null) return;

        WeaponData equipped = weaponController.currentWeapon;
        if (equippedSynced && equipped == lastEquippedData) return;

        lastEquippedData = equipped;
        equippedSynced = true;
        SyncActiveWeaponBonuses();
    }

    #region Consultas

    public int GetLevel(UpgradeDefinition definition)
    {
        return TryGetState(definition, out State state) ? state.Level : 0;
    }

    public float GetAccumulated(UpgradeDefinition definition)
    {
        return TryGetState(definition, out State state) ? state.Accumulated : 0f;
    }

    public bool Owns(UpgradeDefinition definition) => GetLevel(definition) > 0;

    public bool IsBanned(UpgradeDefinition definition)
    {
        return definition != null && !string.IsNullOrEmpty(definition.Id) && banned.Contains(definition.Id);
    }

    public bool IsWeaponStatBanned(WeaponDefinition weapon, PlayerStat stat)
    {
        return weapon != null && !string.IsNullOrEmpty(weapon.Id) && bannedWeaponStats.Contains((weapon.Id, stat));
    }

    public bool IsWeaponEquipped(WeaponDefinition weapon)
    {
        return weaponController != null && weapon != null && weapon.WeaponData != null
               && weaponController.currentWeapon == weapon.WeaponData;
    }

    public float GetWeaponBonus(WeaponDefinition weapon, PlayerStat stat)
    {
        if (weapon == null || string.IsNullOrEmpty(weapon.Id)) return 0f;
        if (!weaponBonuses.TryGetValue(weapon.Id, out Dictionary<PlayerStat, float> bonuses)) return 0f;
        return bonuses.TryGetValue(stat, out float value) ? value : 0f;
    }

    public float GetStatValue(WeaponDefinition weapon, PlayerStat stat)
    {
        if (weapon != null && PlayerStatInfo.IsWeaponScoped(stat)) return GetWeaponBonus(weapon, stat);
        return inventory != null ? inventory.GetStat(stat) : 0f;
    }

    public bool HasFreeSlot(UpgradeKind kind)
    {
        switch (kind)
        {
            case UpgradeKind.Skill: return ownedSkills.Count < maxSkills;
            case UpgradeKind.Weapon: return ownedWeapons.Count - startingWeaponIds.Count < maxWeapons; //el arma inicial no ocupa espacio
            default: return false;
        }
    }

    private bool TryGetState(UpgradeDefinition definition, out State state)
    {
        state = null;
        return definition != null && !string.IsNullOrEmpty(definition.Id) && states.TryGetValue(definition.Id, out state);
    }

    #endregion

    #region Validez

    public bool CanOffer(UpgradeDefinition definition) => CanOffer(definition, OfferType.Standard);

    public bool CanOffer(UpgradeDefinition definition, OfferType type)
    {
        if (definition == null || string.IsNullOrEmpty(definition.Id)) return false;
        if (!definition.EnabledInPool || !definition.HasOffer(type)) return false;

        if (type == OfferType.WeaponStats)
        {
            WeaponDefinition weapon = definition as WeaponDefinition;
            return weapon != null && weapon == CurrentWeapon
                   && GetLevel(weapon) < weapon.MaxLevel
                   && weapon.CanOfferStatUpgrade(this);
        }

        if (banned.Contains(definition.Id)) return false;

        int level = GetLevel(definition);
        if (level >= definition.MaxLevel) return false;

        if (definition is WeaponDefinition weaponToBuy)
        {
            if (level > 0 || IsWeaponEquipped(weaponToBuy)) return false;
        }

        if (level == 0 && !HasFreeSlot(definition.Kind)) return false;

        return definition.IsAvailable(this);
    }

    #endregion

    #region Aplicar

    public bool TryApply(UpgradeDefinition definition)
    {
        if (!CanOffer(definition, OfferType.Standard)) return false;

        UpgradeOption option = definition.CreateOffer(this, OfferType.Standard);
        return option != null && TryApply(option);
    }

    public bool RegisterStartingWeapon(WeaponDefinition weapon)
    {
        if (weapon == null || string.IsNullOrEmpty(weapon.Id) || Owns(weapon)) return false;

        if (inventory == null)
        {
            Debug.LogError("[PlayerUpgrades] Falta la referencia a PlayerInventory.", this);
            return false;
        }

        UpgradeOption option = weapon.CreateOffer(this, OfferType.Standard);
        if (option == null) return false;

        startingWeaponIds.Add(weapon.Id);
        ApplyStandard(option);
        return true;
    }

    public bool TryApply(UpgradeOption option)
    {
        if (option == null || option.IsResolved) return false;

        if (inventory == null)
        {
            Debug.LogError("[PlayerUpgrades] Falta la referencia a PlayerInventory.", this);
            return false;
        }

        UpgradeDefinition definition = option.Definition;
        if (!CanOffer(definition, option.OfferType)) return false;
        if (GetLevel(definition) != option.CurrentLevel) return false; //oferta vieja: el nivel ya no coincide
        if (!ChangesStillFit(option)) return false;

        if (option.OfferType == OfferType.Standard)
        {
            ApplyStandard(option);
            return true;
        }

        if (AnyWeaponStatBanned(option)) return false;
        return ApplyWeaponStats(option);
    }

    private void ApplyStandard(UpgradeOption option)
    {
        UpgradeDefinition definition = option.Definition;
        int from = option.CurrentLevel;
        int to = option.NextLevel;
        bool isNew = from == 0;

        option.Resolve(); //se marca antes de aplicar

        if (!states.TryGetValue(definition.Id, out State state))
        {
            state = new State();
            states.Add(definition.Id, state);
        }

        if (isNew)
        {
            if (definition is SkillDefinition skill) ownedSkills.Add(skill);
            else if (definition is WeaponDefinition weapon) ownedWeapons.Add(weapon);
        }

        state.Level = to;
        state.Accumulated = option.AccumulatedAfter;
        ApplyChanges(option);

        if (isNew) UpgradeAcquired?.Invoke(definition);
        UpgradeLevelChanged?.Invoke(definition, from, to);
    }

    private bool ApplyWeaponStats(UpgradeOption option)
    {
        WeaponDefinition weapon = option.Definition as WeaponDefinition;
        if (weapon == null || !states.TryGetValue(weapon.Id, out State state)) return false;

        option.Resolve();

        int from = state.Level;
        int to = from + 1; //una oferta = UNA mejora recibida = +1 nivel general, traiga una o dos estadisticas
        state.Level = to;

        ApplyChanges(option);

        WeaponUpgradeApplied?.Invoke(weapon, option);
        UpgradeLevelChanged?.Invoke(weapon, from, to); //la HUD se redibuja con este evento
        return true;
    }

    private void ApplyChanges(UpgradeOption option)
    {
        WeaponDefinition weapon = option.Definition as WeaponDefinition;
        bool touchedWeaponBonus = false;

        IReadOnlyList<StatChange> changes = option.Changes;
        for (int i = 0; i < changes.Count; i++)
        {
            StatChange change = changes[i];
            if (change.StatDelta == 0f) continue;

            if (weapon != null && PlayerStatInfo.IsWeaponScoped(change.Stat))
            {
                AddWeaponBonus(weapon, change.Stat, change.StatDelta); //solo para ESA arma
                touchedWeaponBonus = true;
            }
            else
            {
                inventory.AddStat(change.Stat, change.StatDelta);
            }
        }

        if (touchedWeaponBonus) SyncActiveWeaponBonuses();
    }

    //el tope de cada stat se revalida justo antes de aplicar, por si otra fuente lo subio mientras el menu estaba abierto
    private bool ChangesStillFit(UpgradeOption option)
    {
        WeaponDefinition weapon = option.Definition as WeaponDefinition;

        IReadOnlyList<StatChange> changes = option.Changes;
        for (int i = 0; i < changes.Count; i++)
        {
            StatChange change = changes[i];
            if (float.IsPositiveInfinity(change.MaxStatValue)) continue;
            if (GetStatValue(weapon, change.Stat) + change.StatDelta > change.MaxStatValue + 0.0001f) return false;
        }
        return true;
    }

    private bool AnyWeaponStatBanned(UpgradeOption option)
    {
        WeaponDefinition weapon = option.Definition as WeaponDefinition;
        if (weapon == null) return true;

        IReadOnlyList<StatChange> changes = option.Changes;
        for (int i = 0; i < changes.Count; i++)
        {
            if (IsWeaponStatBanned(weapon, changes[i].Stat)) return true;
        }
        return false;
    }

    #endregion

    #region Bonos por arma

    private void AddWeaponBonus(WeaponDefinition weapon, PlayerStat stat, float delta)
    {
        if (!weaponBonuses.TryGetValue(weapon.Id, out Dictionary<PlayerStat, float> bonuses))
        {
            bonuses = new Dictionary<PlayerStat, float>();
            weaponBonuses.Add(weapon.Id, bonuses);
        }

        bonuses.TryGetValue(stat, out float current);
        bonuses[stat] = current + delta;
    }

    private void SyncActiveWeaponBonuses()
    {
        if (inventory == null) return;

        WeaponDefinition active = CurrentWeapon;
        for (int i = 0; i < WeaponScopedStats.Length; i++)
            inventory.SetStat(WeaponScopedStats[i], active != null ? GetWeaponBonus(active, WeaponScopedStats[i]) : 0f);
    }

    #endregion

    #region Banish

    public bool Ban(UpgradeDefinition definition)
    {
        if (definition == null || string.IsNullOrEmpty(definition.Id)) return false;
        if (!banned.Add(definition.Id)) return false;

        UpgradeBanned?.Invoke(definition);
        return true;
    }

    public bool BanOption(UpgradeOption option)
    {
        if (option == null) return false;

        if (option.OfferType == OfferType.Standard)
            return Ban(option.Definition);

        WeaponDefinition weapon = option.Definition as WeaponDefinition;
        if (weapon == null) return false;

        bool any = false;
        IReadOnlyList<StatChange> changes = option.Changes;
        for (int i = 0; i < changes.Count; i++)
            any |= BanWeaponStat(weapon, changes[i].Stat);

        return any;
    }

    public bool BanWeaponStat(WeaponDefinition weapon, PlayerStat stat)
    {
        if (weapon == null || string.IsNullOrEmpty(weapon.Id)) return false;
        if (!bannedWeaponStats.Add((weapon.Id, stat))) return false;

        WeaponStatBanned?.Invoke(weapon, stat);
        return true;
    }

    #endregion
}
