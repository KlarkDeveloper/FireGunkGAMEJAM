using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;

public enum GraphicsPreset { High = 0, Medium = 1, Low = 2 }
public enum AudioChannel { Master = 0, Music = 1, Sfx = 2 }

public readonly struct ResolutionOption
{
    public readonly int Width;
    public readonly int Height;
    public readonly int Hz; // 0 = desconocida
    public readonly RefreshRate RefreshRate;

    public ResolutionOption(int width, int height, RefreshRate refreshRate)
    {
        Width = width;
        Height = height;
        Hz = ToHz(refreshRate);
        RefreshRate = Hz > 0 ? refreshRate : new RefreshRate { numerator = 0, denominator = 1 };
    }

    public string Label => Hz > 0 ? $"{Width} x {Height} ({Hz} Hz)" : $"{Width} x {Height}";

    public static int ToHz(RefreshRate rate)
    {
        if (rate.denominator == 0) return 0;

        double value = rate.value;
        if (double.IsNaN(value) || value < 1d || value > 1000d) return 0;

        return (int)Math.Round(value);
    }
}

[DefaultExecutionOrder(-100)]
public class SettingsManager : MonoBehaviour
{
    public const int FpsVSync = 0;
    public const int FpsUnlimited = -1;

    public event Action SettingsReset;

    private const float SaveDelay = 0.5f;
    private const float MinLinearVolume = 0.0001f; // -80 dB

    private static readonly int[] BaseFrameRates = { 30, 60, 90, 120, 144, 165, 240 };

    private static class Keys
    {
        public const string Fullscreen = "settings.fullscreen";
        public const string Width = "settings.resolution.width";
        public const string Height = "settings.resolution.height";
        public const string Hz = "settings.resolution.hz";
        public const string Sensitivity = "settings.sensitivity";
        public const string Quality = "settings.quality";
        public const string FrameRate = "settings.framerate";
        public static readonly string[] Volumes = { "settings.volume.master", "settings.volume.music", "settings.volume.sfx" };
    }

    #region Inspector

    [Header("Audio Mixer")]
    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private string masterParameter = "MasterVolume";
    [SerializeField] private string musicParameter = "MusicVolume";
    [SerializeField] private string sfxParameter = "SFXVolume";

    [Header("Sensibilidad")]
    [SerializeField] private float minSensitivity = 0.1f;
    [SerializeField] private float maxSensitivity = 10f;

    [Header("Valores predeterminados")]
    [SerializeField] private bool defaultFullscreen = true;
    [SerializeField] private float defaultSensitivity = 2f;
    [SerializeField] private GraphicsPreset defaultQuality = GraphicsPreset.High;
    [SerializeField, Range(0f, 1f)] private float defaultMasterVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float defaultMusicVolume = 0.8f;
    [SerializeField, Range(0f, 1f)] private float defaultSfxVolume = 0.8f;
    [SerializeField] private int defaultFrameRate = FpsVSync;

    [Header("Pantalla")]
    [SerializeField] private bool useExclusiveFullscreen = true; 

    [Header("Nombres en Quality Settings (por prioridad)")]
    [SerializeField] private string[] highQualityNames = { "Alto", "High", "High Fidelity", "Very High", "Ultra" };
    [SerializeField] private string[] mediumQualityNames = { "Medio", "Medium", "Balanced" };
    [SerializeField] private string[] lowQualityNames = { "Bajo", "Low", "Performant", "Very Low" };

    #endregion

    #region State

    private readonly List<ResolutionOption> resolutions = new List<ResolutionOption>();
    private readonly List<int> frameRateOptions = new List<int>();
    private readonly float[] volumes = new float[3];
    private readonly HashSet<string> warnings = new HashSet<string>();

    private bool savePending;
    private float saveTime;

    public static SettingsManager Instance { get; private set; }

    public event Action<float> SensitivityChanged;

    public bool IsFullscreen { get; private set; }
    public int ResolutionIndex { get; private set; }
    public float Sensitivity { get; private set; }
    public float MinSensitivity => minSensitivity;
    public float MaxSensitivity => maxSensitivity;
    public GraphicsPreset Quality { get; private set; }
    public int FrameRateLimit { get; private set; }
    public IReadOnlyList<ResolutionOption> Resolutions => resolutions;
    public IReadOnlyList<int> FrameRateOptions => frameRateOptions;

    #endregion

    #region Unity

    // Permite entrar en Play Mode sin Domain Reload
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        BuildResolutionList();
        LoadSettings();
        BuildFrameRateOptions();
    }

    // Se aplica en Start porque AudioMixer.SetFloat no es fiable en Awake
    private void Start()
    {
        if (Instance == this) ApplyAll();
    }

    private void Update()
    {
        if (savePending && Time.unscaledTime >= saveTime) Flush();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) Flush();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) Flush();
    }

    private void OnApplicationQuit() => Flush();

    private void OnDestroy()
    {
        if (Instance != this) return;

        Flush();
        Instance = null;
    }

    private void OnValidate()
    {
        minSensitivity = Mathf.Max(0.01f, minSensitivity);
        maxSensitivity = Mathf.Max(minSensitivity + 0.01f, maxSensitivity);
        defaultSensitivity = Mathf.Clamp(defaultSensitivity, minSensitivity, maxSensitivity);
        defaultFrameRate = Mathf.Max(FpsUnlimited, defaultFrameRate);
    }

    #endregion

    #region Public API

    public void ResetToDefaults()
    {
        PlayerPrefs.DeleteKey(Keys.Fullscreen);
        PlayerPrefs.DeleteKey(Keys.Width);
        PlayerPrefs.DeleteKey(Keys.Height);
        PlayerPrefs.DeleteKey(Keys.Hz);
        PlayerPrefs.DeleteKey(Keys.Sensitivity);
        PlayerPrefs.DeleteKey(Keys.Quality);
        PlayerPrefs.DeleteKey(Keys.FrameRate);

        foreach (string key in Keys.Volumes)
            PlayerPrefs.DeleteKey(key);

        LoadSettings();
        BuildFrameRateOptions();
        ApplyAll();

        savePending = true;
        Flush();

        SettingsReset?.Invoke();
    }

    public void SetFullscreen(bool value)
    {
        if (value == IsFullscreen) return;

        IsFullscreen = value;
        ApplyScreen();
        PlayerPrefs.SetInt(Keys.Fullscreen, value ? 1 : 0);
        MarkDirty();
    }

    public void SetResolution(int index)
    {
        if (index < 0 || index >= resolutions.Count || index == ResolutionIndex) return;

        ResolutionIndex = index;
        ApplyScreen();
        StoreResolution();
    }

    public void SetSensitivity(float value)
    {
        value = Sanitize(value, minSensitivity, maxSensitivity, defaultSensitivity);
        if (Mathf.Approximately(value, Sensitivity)) return;

        Sensitivity = value;
        PlayerPrefs.SetFloat(Keys.Sensitivity, value);
        MarkDirty();
        SensitivityChanged?.Invoke(value);
    }

    public void SetQuality(GraphicsPreset preset)
    {
        if (!Enum.IsDefined(typeof(GraphicsPreset), preset) || preset == Quality) return;

        Quality = preset;
        ApplyQuality();
        PlayerPrefs.SetInt(Keys.Quality, (int)preset);
        MarkDirty();
    }

    public float GetVolume(AudioChannel channel) => volumes[(int)channel];

    public void SetVolume(AudioChannel channel, float value)
    {
        int i = (int)channel;
        value = Sanitize(value, 0f, 1f, GetDefaultVolume(channel));
        if (Mathf.Approximately(value, volumes[i])) return;

        volumes[i] = value;
        ApplyVolume(channel);
        PlayerPrefs.SetFloat(Keys.Volumes[i], value);
        MarkDirty();
    }

    public void SetFrameRateLimit(int value)
    {
        if (value < FpsUnlimited || value == FrameRateLimit) return;

        FrameRateLimit = value;
        ApplyFrameRate();
        PlayerPrefs.SetInt(Keys.FrameRate, value);
        MarkDirty();
    }

    #endregion

    #region Load and Save

    private void LoadSettings()
    {
        IsFullscreen = PlayerPrefs.GetInt(Keys.Fullscreen, defaultFullscreen ? 1 : 0) == 1;

        Sensitivity = Sanitize(PlayerPrefs.GetFloat(Keys.Sensitivity, defaultSensitivity),
            minSensitivity, maxSensitivity, defaultSensitivity);

        Quality = (GraphicsPreset)PlayerPrefs.GetInt(Keys.Quality, (int)defaultQuality);
        if (!Enum.IsDefined(typeof(GraphicsPreset), Quality)) Quality = defaultQuality;

        for (int i = 0; i < volumes.Length; i++)
        {
            float fallback = GetDefaultVolume((AudioChannel)i);
            volumes[i] = Sanitize(PlayerPrefs.GetFloat(Keys.Volumes[i], fallback), 0f, 1f, fallback);
        }

        FrameRateLimit = PlayerPrefs.GetInt(Keys.FrameRate, defaultFrameRate);
        if (FrameRateLimit < FpsUnlimited) FrameRateLimit = defaultFrameRate;

        LoadResolution();
    }

    private void LoadResolution()
    {
        bool hasSaved = PlayerPrefs.HasKey(Keys.Width) && PlayerPrefs.HasKey(Keys.Height);

        int displayWidth = Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.width;
        int displayHeight = Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.height;

        int width = PlayerPrefs.GetInt(Keys.Width, displayWidth);
        int height = PlayerPrefs.GetInt(Keys.Height, displayHeight);
        int hz = PlayerPrefs.GetInt(Keys.Hz, ResolutionOption.ToHz(Screen.currentResolution.refreshRateRatio));

        ResolutionIndex = FindClosestResolution(width, height, hz);

        ResolutionOption selected = resolutions[ResolutionIndex];
        bool changed = selected.Width != width || selected.Height != height || selected.Hz != hz;

        if (hasSaved && changed) StoreResolution();
    }

    private void StoreResolution()
    {
        ResolutionOption option = resolutions[ResolutionIndex];
        PlayerPrefs.SetInt(Keys.Width, option.Width);
        PlayerPrefs.SetInt(Keys.Height, option.Height);
        PlayerPrefs.SetInt(Keys.Hz, option.Hz);
        MarkDirty();
    }

    private void MarkDirty()
    {
        savePending = true;
        saveTime = Time.unscaledTime + SaveDelay;
    }

    private void Flush()
    {
        if (!savePending) return;

        PlayerPrefs.Save();
        savePending = false;
    }

    [ContextMenu("Mostrar ajustes guardados")]
    private void LogSavedSettings()
    {
        var keys = new List<string>
        {
            Keys.Fullscreen, Keys.Width, Keys.Height, Keys.Hz,
            Keys.Sensitivity, Keys.Quality, Keys.FrameRate
        };
        keys.AddRange(Keys.Volumes);

        foreach (string key in keys)
        {
            string value = "(sin guardar)";

            if (PlayerPrefs.HasKey(key))
            {
                bool isFloat = key == Keys.Sensitivity || Keys.Volumes.Contains(key);
                value = isFloat ? PlayerPrefs.GetFloat(key).ToString("0.###") : PlayerPrefs.GetInt(key).ToString();
            }

            Debug.Log($"[Settings] {key} = {value}");
        }
    }

    #endregion

    #region Apply

    private void ApplyAll()
    {
        ApplyScreen();
        ApplyQuality(); // incluye el límite de FPS

        ApplyVolume(AudioChannel.Master);
        ApplyVolume(AudioChannel.Music);
        ApplyVolume(AudioChannel.Sfx);

        SensitivityChanged?.Invoke(Sensitivity);
    }

    private void ApplyScreen()
    {
        ResolutionOption option = resolutions[ResolutionIndex];
        FullScreenMode mode = FullScreenMode.Windowed;

        if (IsFullscreen)
        {
            bool exclusive = useExclusiveFullscreen && Application.platform == RuntimePlatform.WindowsPlayer;
            mode = exclusive ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.FullScreenWindow;
        }

        Screen.SetResolution(option.Width, option.Height, mode, option.RefreshRate);
    }

    private void ApplyQuality()
    {
        int level = FindQualityLevel(Quality);

        if (level >= 0 && level != QualitySettings.GetQualityLevel())
            QualitySettings.SetQualityLevel(level, true);

        ApplyFrameRate();
    }

    private void ApplyFrameRate()
    {
        QualitySettings.vSyncCount = FrameRateLimit == FpsVSync ? 1 : 0;

        if (FrameRateLimit > 0)
        {
            Application.targetFrameRate = FrameRateLimit;
        }
        else if (Application.isMobilePlatform)
        {
            int hz = ResolutionOption.ToHz(Screen.currentResolution.refreshRateRatio);
            Application.targetFrameRate = hz > 0 ? hz : 60;
        }
        else
        {
            Application.targetFrameRate = -1;
        }
    }

    private void ApplyVolume(AudioChannel channel)
    {
        if (audioMixer == null)
        {
            WarnOnce("No hay AudioMixer asignado en SettingsManager.");
            return;
        }

        string parameter = channel == AudioChannel.Master ? masterParameter
            : channel == AudioChannel.Music ? musicParameter
            : sfxParameter;

        float decibels = Mathf.Log10(Mathf.Max(volumes[(int)channel], MinLinearVolume)) * 20f;

        if (string.IsNullOrWhiteSpace(parameter) || !audioMixer.SetFloat(parameter, decibels))
            WarnOnce($"El parámetro '{parameter}' ({channel}) no está expuesto en el AudioMixer.");
    }

    #endregion

    #region Options

    private void BuildResolutionList()
    {
        var unique = new Dictionary<(int, int, int), ResolutionOption>();

        foreach (Resolution resolution in Screen.resolutions)
        {
            if (resolution.width <= 0 || resolution.height <= 0) continue;

            var option = new ResolutionOption(resolution.width, resolution.height, resolution.refreshRateRatio);
            var key = (option.Width, option.Height, option.Hz);

            // 59.94 y 60 Hz se verían iguales: se conserva la frecuencia más alta
            if (!unique.TryGetValue(key, out ResolutionOption current) ||
                (option.Hz > 0 && option.RefreshRate.value > current.RefreshRate.value))
            {
                unique[key] = option;
            }
        }

        resolutions.Clear();
        resolutions.AddRange(unique.Values
            .GroupBy(o => (o.Width, o.Height))
            .SelectMany(group => group.Any(o => o.Hz > 0) ? group.Where(o => o.Hz > 0) : group)
            .OrderBy(o => o.Width)
            .ThenBy(o => o.Height)
            .ThenBy(o => o.Hz));

        if (resolutions.Count == 0)
            resolutions.Add(new ResolutionOption(Screen.width, Screen.height, Screen.currentResolution.refreshRateRatio));
    }

    private void BuildFrameRateOptions()
    {
        var limits = new SortedSet<int>(BaseFrameRates);

        foreach (ResolutionOption option in resolutions)
        {
            if (option.Hz >= 30) limits.Add(option.Hz);
        }

        if (FrameRateLimit > 0) limits.Add(FrameRateLimit);

        frameRateOptions.Clear();
        frameRateOptions.Add(FpsVSync);
        frameRateOptions.AddRange(limits);
        frameRateOptions.Add(FpsUnlimited);
    }

    private int FindClosestResolution(int width, int height, int hz)
    {
        int best = 0;
        long bestScore = long.MaxValue;

        for (int i = 0; i < resolutions.Count; i++)
        {
            ResolutionOption option = resolutions[i];
            long size = Math.Abs((long)option.Width - width) + Math.Abs((long)option.Height - height);
            long score = size * 10000 + Math.Abs((long)option.Hz - hz);

            if (score >= bestScore) continue;

            best = i;
            bestScore = score;
        }

        return best;
    }

    private int FindQualityLevel(GraphicsPreset preset)
    {
        string[] levels = QualitySettings.names;
        if (levels.Length == 0) return -1;

        string[] candidates = preset == GraphicsPreset.High ? highQualityNames
            : preset == GraphicsPreset.Medium ? mediumQualityNames
            : lowQualityNames;

        foreach (string candidate in candidates)
        {
            int index = Array.FindIndex(levels,
                level => string.Equals(level.Trim(), candidate.Trim(), StringComparison.OrdinalIgnoreCase));

            if (index >= 0) return index;
        }

        int fallback = preset == GraphicsPreset.High ? levels.Length - 1
            : preset == GraphicsPreset.Medium ? (levels.Length - 1) / 2
            : 0;

        WarnOnce($"No hay un nivel de calidad para {preset}. Se usa '{levels[fallback]}'.");
        return fallback;
    }

    #endregion

    #region Helpers

    private float GetDefaultVolume(AudioChannel channel)
    {
        return channel == AudioChannel.Master ? defaultMasterVolume
            : channel == AudioChannel.Music ? defaultMusicVolume
            : defaultSfxVolume;
    }

    private static float Sanitize(float value, float min, float max, float fallback)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) value = fallback;
        return Mathf.Clamp(value, min, max);
    }

    private void WarnOnce(string message)
    {
        if (warnings.Add(message)) Debug.LogWarning($"[Settings] {message}", this);
    }

    #endregion
}
