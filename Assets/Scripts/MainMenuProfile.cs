using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuProfile : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text recordText;
    [SerializeField] private RawImage profileImage;

    [Header("Profile")]
    [Tooltip("Off = always use the fallback name and no picture (good for recording or streaming)")]
    [SerializeField] private bool useWindowsProfile = true;
    [SerializeField] private string fallbackName = "Player";

    private void OnEnable() => RecordManager.RecordChanged += ShowRecord;
    private void OnDisable() => RecordManager.RecordChanged -= ShowRecord;

    private Texture2D picture;

    private void Start()
    {
        ShowProfile();
        ShowRecord();
    }

    private void OnDestroy()
    {
        if (picture != null)
            Destroy(picture);
    }

    private void ShowProfile()
    {
        string userName = useWindowsProfile ? WindowsProfile.GetUserName() : null;

        // no name = Player and no picture
        if (userName == null)
        {
            SetName(fallbackName);
            HidePicture();
            return;
        }

        SetName(userName);

        picture = WindowsProfile.LoadPicture();

        if (picture == null || profileImage == null)
        {
            HidePicture();
            return;
        }

        profileImage.texture = picture;
        profileImage.gameObject.SetActive(true);
    }

    private void ShowRecord()
    {
        if (recordText == null)
            return;

        RecordData record = RecordManager.Load();

        recordText.gameObject.SetActive(record.HasRecord);

        if (!record.HasRecord)
            return;

        recordText.text = $"Best Record\nKills: {record.kills}\nTime: {RecordManager.FormatTime(record.time)}";
    }

    private void SetName(string value)
    {
        if (nameText != null)
            nameText.text = value;
    }

    private void HidePicture()
    {
        if (profileImage != null)
            profileImage.gameObject.SetActive(false);
    }
}
