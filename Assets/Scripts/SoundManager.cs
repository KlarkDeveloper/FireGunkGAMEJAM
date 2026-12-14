using UnityEngine;
using UnityEngine.Audio;

public enum SoundCategory
{
    SFX,
    MUSIC
}

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Mixer")]
    [Tooltip("El AudioMixer principal. Debe tener parámetros expuestos llamados MasterVolume y SFXVolume. El volumen de música se gestiona en MusicManager (MUSICVolume).")]
    [SerializeField] private AudioMixer mainMixer;
    [Tooltip("Grupo del mixer al que van los efectos de sonido.")]
    [SerializeField] private AudioMixerGroup sfxGroup;

    [Header("Variación por defecto (si no se especifica una al llamar)")]
    [Range(0f, 0.5f)] public float defaultPitchVariance = 0.05f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public AudioMixerGroup GetGroup(SoundCategory category)
    {
        if (category == SoundCategory.MUSIC)
        {
            return MusicManager.Instance != null ? MusicManager.Instance.MusicGroup : null;
        }

        return sfxGroup;
    }

    public void PlaySound(SoundCategory category, AudioClip clip, float volume = 1f, float pitchVariance = -1f, float basePitch = 1f)
    {
        PlayInternal(clip, transform.position, false, volume, pitchVariance, category, null, basePitch);
    }

    public void PlaySound3D(SoundCategory category, AudioClip clip, Vector3 position, float volume = 1f, float pitchVariance = -1f, Transform follow = null, float basePitch = 1f)
    {
        PlayInternal(clip, position, true, volume, pitchVariance, category, follow, basePitch);
    }

    void PlayInternal(AudioClip clip, Vector3 position, bool is3D, float volume, float pitchVariance, SoundCategory category, Transform follow = null, float basePitch = 1f)
    {
        if (clip == null) return;

        float variance = pitchVariance < 0f ? defaultPitchVariance : pitchVariance;
        float pitch = basePitch * (1f + Random.Range(-variance, variance));

        GameObject tempGO = new GameObject($"TempAudio_{category}_{clip.name}");
        tempGO.transform.position = position;

        AudioSource source = tempGO.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.spatialBlend = is3D ? 1f : 0f;
        source.outputAudioMixerGroup = GetGroup(category);
        source.Play();

        if (follow != null)
        {
            tempGO.AddComponent<FollowAudioSource>().Target = follow;
        }

        Destroy(tempGO, clip.length / Mathf.Max(0.01f, pitch));
    }

    public void SetCategoryVolume(SoundCategory category, float linear)
    {
        if (category == SoundCategory.MUSIC)
        {
            if (MusicManager.Instance != null) MusicManager.Instance.SetMusicVolume(linear);
            return;
        }

        SetExposedVolume("SFXVolume", linear);
    }

    public void SetMasterVolume(float linear)
    {
        SetExposedVolume("MasterVolume", linear);
    }

    void SetExposedVolume(string parameter, float linear)
    {
        if (mainMixer == null) return;

        float db = linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
        mainMixer.SetFloat(parameter, db);
    }
}
