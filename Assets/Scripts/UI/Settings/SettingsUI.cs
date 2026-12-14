using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SettingsUI : MonoBehaviour
{
    #region Inspector

    [Header("Pantalla")]
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private TMP_Dropdown resolutionDropdown;
    [SerializeField] private TMP_Dropdown qualityDropdown;
    [SerializeField] private TMP_Dropdown frameRateDropdown;

    [Header("Control")]
    [SerializeField] private TMP_InputField sensitivityInput;

    [Header("Audio")]
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;

    [Header("Datos")]
    [SerializeField] private Button clearDataButton; // Sin acción por ahora

    [Header("Textos")]
    [SerializeField] private string[] qualityLabels = { "Alto", "Medio", "Bajo" };
    [SerializeField] private string vSyncLabel = "VSync";
    [SerializeField] private string unlimitedLabel = "Unlimited";

    #endregion

    private SettingsManager settings;
    private PlayerCamera playerCamera;
    private bool isRefreshing;

    public Button ClearDataButton => clearDataButton;

    #region Unity

    private void OnEnable()
    {
        settings = SettingsManager.Instance;

        if (settings == null)
        {
            Debug.LogWarning("[Settings] No hay SettingsManager en la escena.", this);
            return;
        }

        Refresh();
        AddListeners();
        ApplyCameraSensitivity();
    }

    private void OnDisable() => RemoveListeners();

    #endregion

    #region Sync

    public void Refresh()
    {
        if (settings == null) return;

        isRefreshing = true;

        if (fullscreenToggle != null)
            fullscreenToggle.SetIsOnWithoutNotify(settings.IsFullscreen);

        var resolutionLabels = new List<string>();
        foreach (ResolutionOption option in settings.Resolutions) resolutionLabels.Add(option.Label);
        FillDropdown(resolutionDropdown, resolutionLabels, settings.ResolutionIndex);

        FillDropdown(qualityDropdown, new List<string>(qualityLabels), (int)settings.Quality);

        var frameRateLabels = new List<string>();
        int frameRateIndex = 0;

        for (int i = 0; i < settings.FrameRateOptions.Count; i++)
        {
            int limit = settings.FrameRateOptions[i];
            if (limit == settings.FrameRateLimit) frameRateIndex = i;

            frameRateLabels.Add(limit == SettingsManager.FpsVSync ? vSyncLabel
                : limit == SettingsManager.FpsUnlimited ? unlimitedLabel
                : $"{limit} FPS");
        }

        FillDropdown(frameRateDropdown, frameRateLabels, frameRateIndex);

        ShowSensitivity();
        SetupSlider(masterSlider, 0f, 1f, settings.GetVolume(AudioChannel.Master));
        SetupSlider(musicSlider, 0f, 1f, settings.GetVolume(AudioChannel.Music));
        SetupSlider(sfxSlider, 0f, 1f, settings.GetVolume(AudioChannel.Sfx));

        isRefreshing = false;
    }

    private static void FillDropdown(TMP_Dropdown dropdown, List<string> labels, int index)
    {
        if (dropdown == null) return;

        dropdown.ClearOptions();
        dropdown.AddOptions(labels);
        dropdown.SetValueWithoutNotify(index);
        dropdown.RefreshShownValue();
    }

    private static void SetupSlider(Slider slider, float min, float max, float value)
    {
        if (slider == null) return;

        slider.wholeNumbers = false;
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(value);
    }

    private void ShowSensitivity()
    {
        if (sensitivityInput != null)
            sensitivityInput.SetTextWithoutNotify(settings.Sensitivity.ToString("0.###", CultureInfo.InvariantCulture));
    }

    #endregion

    #region Listeners

    private void AddListeners()
    {
        if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
        if (resolutionDropdown != null) resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);
        if (qualityDropdown != null) qualityDropdown.onValueChanged.AddListener(OnQualityChanged);
        if (frameRateDropdown != null) frameRateDropdown.onValueChanged.AddListener(OnFrameRateChanged);
        if (sensitivityInput != null) sensitivityInput.onEndEdit.AddListener(OnSensitivityEdited);
        if (masterSlider != null) masterSlider.onValueChanged.AddListener(OnMasterChanged);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxChanged);
    }

    private void RemoveListeners()
    {
        if (fullscreenToggle != null) fullscreenToggle.onValueChanged.RemoveListener(OnFullscreenChanged);
        if (resolutionDropdown != null) resolutionDropdown.onValueChanged.RemoveListener(OnResolutionChanged);
        if (qualityDropdown != null) qualityDropdown.onValueChanged.RemoveListener(OnQualityChanged);
        if (frameRateDropdown != null) frameRateDropdown.onValueChanged.RemoveListener(OnFrameRateChanged);
        if (sensitivityInput != null) sensitivityInput.onEndEdit.RemoveListener(OnSensitivityEdited);
        if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(OnMasterChanged);
        if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
    }

    private void OnFullscreenChanged(bool value)
    {
        if (!isRefreshing) settings.SetFullscreen(value);
    }

    private void OnResolutionChanged(int index)
    {
        if (!isRefreshing) settings.SetResolution(index);
    }

    private void OnQualityChanged(int index)
    {
        if (!isRefreshing) settings.SetQuality((GraphicsPreset)index);
    }

    private void OnFrameRateChanged(int index)
    {
        if (isRefreshing || index < 0 || index >= settings.FrameRateOptions.Count) return;
        settings.SetFrameRateLimit(settings.FrameRateOptions[index]);
    }

    private void OnSensitivityEdited(string text)
    {
        if (isRefreshing) return;

        if (float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            settings.SetSensitivity(value);

        ApplyCameraSensitivity();

        ShowSensitivity();
    }

    private void ApplyCameraSensitivity()
    {
        if (playerCamera == null) playerCamera = FindObjectOfType<PlayerCamera>(true);
        if (playerCamera != null) playerCamera.SetSensitivity(settings.Sensitivity);
    }

    private void OnMasterChanged(float value) => SetVolume(AudioChannel.Master, value);
    private void OnMusicChanged(float value) => SetVolume(AudioChannel.Music, value);
    private void OnSfxChanged(float value) => SetVolume(AudioChannel.Sfx, value);

    private void SetVolume(AudioChannel channel, float value)
    {
        if (!isRefreshing) settings.SetVolume(channel, value);
    }

    #endregion
}
