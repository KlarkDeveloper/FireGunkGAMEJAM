using System.Collections.Generic;
using UnityEngine;

public class MusicPlaylist
{
    public readonly List<AudioClip> Tracks;
    public readonly float MinSilence;
    public readonly float MaxSilence;
    public readonly float Volume;
    public readonly int NoRepeatCount;

    /// <param name="minSilence">slielcen.</param>
    /// <param name="maxSilence">maximo silencio.</param>
    /// <param name="volume">volumen playlist gogogo.</param>
    /// <param name="noRepeatCount">Cuantas canciones deben sonar.</param>
    public MusicPlaylist(IEnumerable<AudioClip> tracks, float minSilence = 0f, float maxSilence = 0f, float volume = 1f, int noRepeatCount = 2)
    {
        Tracks = new List<AudioClip>(tracks);
        MinSilence = Mathf.Min(minSilence, maxSilence);
        MaxSilence = Mathf.Max(minSilence, maxSilence);
        Volume = Mathf.Clamp01(volume);
        NoRepeatCount = Mathf.Max(0, noRepeatCount);
    }
}
