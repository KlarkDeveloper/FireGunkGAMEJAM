using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UpgradeCardView : MonoBehaviour, IPointerEnterHandler
{
    [Header("Logica")]
    [SerializeField] private UpgradeSelectionMenu menu;
    [SerializeField, Min(0)] private int index;

    [Header("Visual (todo hijo de 'content')")]
    [SerializeField] private GameObject content;
    [SerializeField] private Button button;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text kindText;
    [SerializeField] private GameObject selectedFrame;
    [SerializeField] private GameObject banishOverlay;

    [Header("Textos fijos")]
    [SerializeField] private string newLabel = "NEW";
    [SerializeField] private string maxLabel = " (MAX)";
    [SerializeField] private string skillLabel = "Skill";
    [SerializeField] private string weaponLabel = "Weapon";
    [SerializeField] private string weaponUpgradeLabel = "Weapon Upgrade";

    [Header("Color de la rareza")]
    [SerializeField] private bool tintLevelTextByRarity = true;
    [SerializeField] private Color[] rarityColors =
    {
        new Color(0.85f, 0.85f, 0.85f, 1f), // Common
        new Color(0.40f, 0.90f, 0.40f, 1f), // Uncommon
        new Color(0.35f, 0.60f, 1.00f, 1f), // Rare
        new Color(0.75f, 0.40f, 1.00f, 1f), // Epic
        new Color(1.00f, 0.60f, 0.15f, 1f)  // Legendary
    };

    private void OnEnable()
    {
        if (menu == null)
        {
            Debug.LogError("[UpgradeCardView] Falta asignar el UpgradeSelectionMenu.", this);
            return;
        }

        menu.OptionsChanged += Redraw;
        menu.SelectionChanged += OnSelectionChanged;
        menu.BanishModeChanged += OnBanishModeChanged;
        if (button != null) button.onClick.AddListener(OnClicked);

        Redraw();
        OnSelectionChanged(menu.SelectedIndex);
        OnBanishModeChanged(menu.BanishMode);
    }

    private void OnDisable()
    {
        if (menu == null) return;

        menu.OptionsChanged -= Redraw;
        menu.SelectionChanged -= OnSelectionChanged;
        menu.BanishModeChanged -= OnBanishModeChanged;
        if (button != null) button.onClick.RemoveListener(OnClicked);
    }

    private void Redraw()
    {
        UpgradeOption option = index < menu.Options.Count ? menu.Options[index] : null;

        if (content != null) content.SetActive(option != null);
        if (option == null) return;

        if (icon != null)
        {
            icon.sprite = option.Icon;
            icon.enabled = option.Icon != null;
        }

        if (nameText != null) nameText.text = option.Name;
        if (descriptionText != null) descriptionText.text = option.Description;

        if (levelText != null)
        {
            levelText.text = UpgradeRarityInfo.GetName(option.Rarity);

            if (tintLevelTextByRarity && rarityColors != null && (int)option.Rarity < rarityColors.Length)
                levelText.color = rarityColors[(int)option.Rarity];
        }

        if (kindText != null)
        {
            string kindName;
            switch (option.Kind)
            {
                case UpgradeKind.Weapon: kindName = weaponLabel; break;
                case UpgradeKind.WeaponUpgrade: kindName = weaponUpgradeLabel; break;
                default: kindName = skillLabel; break;
            }

            string detail = option.IsNew ? newLabel : "Lv " + option.CurrentLevel + " > " + option.NextLevel;
            if (option.ReachesMaxLevel) detail += maxLabel;
            kindName += " - " + detail;

            kindText.text = kindName;
        }
    }

    private void OnSelectionChanged(int selectedIndex)
    {
        if (selectedFrame != null) selectedFrame.SetActive(selectedIndex == index);
    }

    private void OnBanishModeChanged(bool active)
    {
        if (banishOverlay != null) banishOverlay.SetActive(active);
    }

    private void OnClicked()
    {
        menu.ChooseOption(index);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (menu != null && index < menu.Options.Count)
            menu.SetSelectedIndex(index);
    }
}
