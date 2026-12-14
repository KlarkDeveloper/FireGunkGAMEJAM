using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class MusicManager : MonoBehaviour
{
    public static MusicManager Instance { get; private set; }

    [Header("Mixer")]   
    [SerializeField] private AudioMixer mainMixer;
    [SerializeField] private AudioMixerGroup musicGroup;

    [Header("Música")]
    [SerializeField] private AudioClip[] tracks;
    [SerializeField] private bool playOnStart = true;
    [Range(0f, 1f)][SerializeField] private float tracksVolume = 1f;
    [Min(0f)][SerializeField] private float minSilence = 0f;
    [Min(0f)][SerializeField] private float maxSilence = 0f;
    [Min(0)][SerializeField] private int noRepeatCount = 1;

    public event Action<AudioClip> OnTrackStarted;
    public event Action OnSilenceStarted;
    public event Action OnMusicStopped;

    private AudioSource source;
    private Coroutine playlistRoutine;
    private Coroutine fadeRoutine;

    private readonly List<AudioClip> queue = new List<AudioClip>();
    private float silenceMin;
    private float silenceMax;
    private int repeatWindow;

    private readonly List<int> recent = new List<int>();
    private readonly List<int> candidates = new List<int>();

    public AudioMixerGroup MusicGroup => musicGroup;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = musicGroup;
    }

    void Start()
    {
        if (playOnStart) PlayTracks();
    }

    public void SetMusicVolume(float linear)
    {
        if (mainMixer == null) return;

        float db = linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
        mainMixer.SetFloat("MUSICVolume", db);
    }

    public void PlayTracks()
    {
        Play(tracks, tracksVolume, minSilence, maxSilence, noRepeatCount);
    }

    public void PlayPlaylist(MusicPlaylist playlist)
    {
        if (playlist == null) return;

        Play(playlist.Tracks, playlist.Volume, playlist.MinSilence, playlist.MaxSilence, playlist.NoRepeatCount);
    }

    public void StopMusic(float fadeOutTime = 0f)
    {
        if (playlistRoutine != null)
        {
            StopCoroutine(playlistRoutine);
            playlistRoutine = null;
        }

        queue.Clear();

        if (fadeOutTime > 0f)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeOutRoutine(fadeOutTime));
        }
        else
        {
            source.Stop();
            OnMusicStopped?.Invoke();
        }
    }

    void Play(IEnumerable<AudioClip> clips, float volume, float minGap, float maxGap, int noRepeat)
    {
        if (clips == null) return;

        List<AudioClip> valid = new List<AudioClip>();
        foreach (AudioClip clip in clips)
        {
            if (clip != null) valid.Add(clip);
        }

        if (valid.Count == 0) return;

        StopCurrentRoutines();

        queue.Clear();
        queue.AddRange(valid);
        silenceMin = minGap;
        silenceMax = Mathf.Max(minGap, maxGap);    
        repeatWindow = Mathf.Clamp(noRepeat, 0, queue.Count - 1);
        recent.Clear();
        source.volume = volume;

        playlistRoutine = StartCoroutine(PlaylistRoutine());
    }

    void StopCurrentRoutines()
    {
        if (playlistRoutine != null) StopCoroutine(playlistRoutine);
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        source.Stop();
    }

    IEnumerator PlaylistRoutine()
    {
        while (queue.Count > 0)
        {
            AudioClip clip = queue[PickRandomIndex()];

            source.clip = clip;
            source.Play();
            OnTrackStarted?.Invoke(clip);

            yield return new WaitForSeconds(clip.length);

            float silence = UnityEngine.Random.Range(silenceMin, silenceMax);
            if (silence > 0f)
            {
                OnSilenceStarted?.Invoke();
                yield return new WaitForSeconds(silence);
            }
        }
    }

    int PickRandomIndex()
    {       
        candidates.Clear();
        for (int i = 0; i < queue.Count; i++)
        {
            if (!recent.Contains(i)) candidates.Add(i);
        }

        int pick = candidates[UnityEngine.Random.Range(0, candidates.Count)];

        recent.Add(pick);
        while (recent.Count > repeatWindow)
        {
            recent.RemoveAt(0);
        }

        return pick;
    }

    IEnumerator FadeOutRoutine(float duration)
    {
        float startVolume = source.volume;
        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(startVolume, 0f, t / duration);
            yield return null;
        }

        source.Stop();
        source.volume = startVolume;
        fadeRoutine = null;
        OnMusicStopped?.Invoke();
    }
}
