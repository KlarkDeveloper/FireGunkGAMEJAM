using System;
using System.IO;
using UnityEngine;

[Serializable]
public class RecordData
{
    public int kills;
    public float time;

    public bool HasRecord => kills > 0;
}

public static class RecordManager
{
    private const string FileName = "record.json";

    private static RecordData cached;
    public static event Action RecordChanged;

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    public static RecordData Load()
    {
        if (cached != null)
            return cached;

        cached = new RecordData();

        try
        {
            if (File.Exists(FilePath))
            {
                RecordData loaded = JsonUtility.FromJson<RecordData>(File.ReadAllText(FilePath));
                if (loaded != null)
                    cached = loaded;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("Record load failed: " + e.Message);
        }

        return cached;
    }

    // returns true only if it was a new record
    public static bool TrySave(int kills, float time)
    {
        RecordData best = Load();

        // only kills count, same kills = keep the old one
        if (kills <= best.kills)
            return false;

        cached = new RecordData { kills = kills, time = time };

        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(cached));
        }
        catch (Exception e)
        {
            Debug.LogWarning("Record save failed: " + e.Message);
        }

        RecordChanged?.Invoke();

        return true;
    }

    public static void Reset()
    {
        cached = new RecordData();

        try
        {
            if (File.Exists(FilePath))
                File.Delete(FilePath);
        }
        catch (Exception e)
        {
            Debug.LogWarning("Record reset failed: " + e.Message);
        }

        RecordChanged?.Invoke();
    }

    public static string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        int hours = total / 3600;
        int minutes = (total % 3600) / 60;
        int secs = total % 60;

        return $"{hours}h{minutes:00}m{secs:00}s";
    }
}
