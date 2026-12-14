using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class WindowsProfile
{
    private const int MaxCandidates = 16;

    // null if cant get it
    public static string GetUserName()
    {
        try
        {
            string name = Environment.UserName;
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }
        catch (Exception)
        {
            return null;
        }
    }

    // null if cant get it (or not windows)
    public static Texture2D LoadPicture()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string folder = Path.Combine(appData, "Microsoft", "Windows", "AccountPictures");

            if (!Directory.Exists(folder))
                return null;

            string[] files = Directory.GetFiles(folder, "*.accountpicture-ms");
            if (files.Length == 0)
                return null;

            // newest file is the current picture
            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));

            return ExtractBestImage(File.ReadAllBytes(files[0]));
        }
        catch (Exception e)
        {
            Debug.LogWarning("Profile picture failed: " + e.Message);
        }
#endif
        return null;
    }

    // the file has some jpg/png inside, we try all and keep the biggest
    private static Texture2D ExtractBestImage(byte[] data)
    {
        Texture2D best = null;

        foreach (int start in FindImageStarts(data))
        {
            byte[] slice = new byte[data.Length - start];
            Buffer.BlockCopy(data, start, slice, 0, slice.Length);

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            if (tex.LoadImage(slice) && (best == null || tex.width * tex.height > best.width * best.height))
            {
                if (best != null)
                    UnityEngine.Object.Destroy(best);

                best = tex;
            }
            else
            {
                UnityEngine.Object.Destroy(tex);
            }
        }

        return best;
    }

    private static List<int> FindImageStarts(byte[] data)
    {
        List<int> starts = new List<int>();

        for (int i = 0; i < data.Length - 8; i++)
        {
            bool jpg = data[i] == 0xFF && data[i + 1] == 0xD8 && data[i + 2] == 0xFF;
            bool png = data[i] == 0x89 && data[i + 1] == 0x50 && data[i + 2] == 0x4E && data[i + 3] == 0x47;

            if (!jpg && !png)
                continue;

            starts.Add(i);

            if (starts.Count >= MaxCandidates)
                break;
        }

        return starts;
    }
}
