using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public class OwnedSlotView
{
    [Tooltip("Objeto raiz del slot. Se oculta si el slot esta vacio.")]
    public GameObject root;
    public Image icon;
    public TMP_Text nameText;
    public TMP_Text levelText;
}

public class OwnedUpgradesView : MonoBehaviour
{
    [SerializeField] private PlayerUpgrades playerUpgrades;
    [SerializeField] private OwnedSlotView[] skillSlots;
    [SerializeField] private OwnedSlotView weaponSlot;
    [SerializeField] private string levelPrefix = "Lv ";

    [Header("Baneados")]
    [SerializeField] private Color normalIconColor = Color.white;
    [SerializeField] private Color bannedIconColor = new Color(0.35f, 0.35f, 0.35f, 1f);

    private void OnEnable()
    {
        if (playerUpgrades == null)
        {
            Debug.LogError("[OwnedUpgradesView] Falta asignar PlayerUpgrades.", this);
            return;
        }

        playerUpgrades.UpgradeLevelChanged += OnLevelChanged;
        playerUpgrades.UpgradeBanned += OnBanned;
        Redraw();
    }

    private void OnDisable()
    {
        if (playerUpgrades == null) return;

        playerUpgrades.UpgradeLevelChanged -= OnLevelChanged;
        playerUpgrades.UpgradeBanned -= OnBanned;
    }

    private void OnLevelChanged(UpgradeDefinition definition, int fromLevel, int toLevel)
    {
        Redraw();
    }

    private void OnBanned(UpgradeDefinition definition)
    {
        Redraw();
    }

    private void Redraw()
    {
        for (int i = 0; i < skillSlots.Length; i++)
        {
            SkillDefinition skill = i < playerUpgrades.OwnedSkills.Count ? playerUpgrades.OwnedSkills[i] : null;
            Fill(skillSlots[i], skill);
        }

        Fill(weaponSlot, playerUpgrades.CurrentWeapon);
    }

    private void Fill(OwnedSlotView slot, UpgradeDefinition definition)
    {
        if (slot == null) return;

        if (slot.root != null) slot.root.SetActive(definition != null);
        if (definition == null) return;

        if (slot.icon != null)
        {
            slot.icon.sprite = definition.Icon;
            slot.icon.enabled = definition.Icon != null;
            slot.icon.color = playerUpgrades.IsBanned(definition) ? bannedIconColor : normalIconColor;
        }

        if (slot.nameText != null) slot.nameText.text = definition.DisplayName;
        if (slot.levelText != null) slot.levelText.text = levelPrefix + playerUpgrades.GetLevel(definition);
    }
}
