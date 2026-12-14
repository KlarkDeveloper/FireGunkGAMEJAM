using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UpgradeMenuControls : MonoBehaviour
{
    [SerializeField] private UpgradeSelectionMenu menu;

    [Header("Botones")]
    [SerializeField] private Button skipButton;
    [SerializeField] private Button refreshButton;
    [SerializeField] private Button banishButton;

    [Header("Opcionales")]
    [SerializeField] private TMP_Text refreshCountText;
    [SerializeField] private TMP_Text banishCountText;
    [SerializeField] private GameObject banishModeIndicator;

    private void OnEnable()
    {
        if (menu == null)
        {
            Debug.LogError("[UpgradeMenuControls] Falta asignar el UpgradeSelectionMenu.", this);
            return;
        }

        if (skipButton != null) skipButton.onClick.AddListener(menu.Skip);
        if (refreshButton != null) refreshButton.onClick.AddListener(menu.Refresh);
        if (banishButton != null) banishButton.onClick.AddListener(menu.ToggleBanishMode);

        menu.OptionsChanged += Redraw;
        menu.ChargesChanged += Redraw;
        menu.BanishModeChanged += OnBanishModeChanged;

        Redraw();
    }

    private void OnDisable()
    {
        if (menu == null) return;

        if (skipButton != null) skipButton.onClick.RemoveListener(menu.Skip);
        if (refreshButton != null) refreshButton.onClick.RemoveListener(menu.Refresh);
        if (banishButton != null) banishButton.onClick.RemoveListener(menu.ToggleBanishMode);

        menu.OptionsChanged -= Redraw;
        menu.ChargesChanged -= Redraw;
        menu.BanishModeChanged -= OnBanishModeChanged;
    }

    private void OnBanishModeChanged(bool active)
    {
        Redraw();
    }

    private void Redraw()
    {
        //Refresh se apaga si no hay cargas o no hay alternativas distintas a las que ya ves
        if (refreshButton != null) refreshButton.interactable = menu.CanRefresh;

        //Banish sigue activo mientras el modo este encendido, para poder apagarlo
        if (banishButton != null) banishButton.interactable = menu.BanishMode || menu.CanBanish;

        if (refreshCountText != null) refreshCountText.text = FormatCharges(menu.RefreshesLeft);
        if (banishCountText != null) banishCountText.text = FormatCharges(menu.BanishesLeft);
        if (banishModeIndicator != null) banishModeIndicator.SetActive(menu.BanishMode);
    }

    private static string FormatCharges(int charges)
    {
        return charges < 0 ? string.Empty : "(" + charges + ")"; //-1 = ilimitadas
    }
}
