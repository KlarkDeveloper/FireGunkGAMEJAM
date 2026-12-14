using UnityEngine;

public class ResetDataButton : MonoBehaviour
{
    public void ResetAll()
    {
        if (SettingsManager.Instance != null)
            SettingsManager.Instance.ResetToDefaults();

        RecordManager.Reset();
    }
}