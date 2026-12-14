using System.Collections;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

public class DeathScreen : MonoBehaviour
{
    public GameObject deathMenuUI;
    public GameObject aliveHUDUI;

    [Header("References")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private LevelLoader levelLoader;

    [Header("Stats")]
    [SerializeField] private TMP_Text killsSourceText;
    [SerializeField] private TMP_Text statsText;
    [SerializeField] private TMP_Text currentText;
    [SerializeField] private float fadeDuration = 0.5f;

    private CanvasGroup statsGroup;
    private CanvasGroup currentGroup;
    private Coroutine fadeRoutine;

    private bool statsVisible;
    private bool isTransitioning;

    private void Start()
    {
        statsGroup = GetCanvasGroup(statsText);
        currentGroup = GetCanvasGroup(currentText);

        statsGroup.alpha = 0f;
        statsText.gameObject.SetActive(false);
    }

    public void ActivateDeathMenu()
    {
        SaveRecord();

        aliveHUDUI.SetActive(false);
        deathMenuUI.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void SaveRecord()
    {
        int kills = ReadKills();
        float time = gameManager != null ? gameManager.RunTime : 0f;

        RecordManager.TrySave(kills, time);
    }

    public void Stats()
    {
        if (isTransitioning) return;

        statsVisible = !statsVisible;
        fadeRoutine = StartCoroutine(Transition(statsVisible));
    }

    public void OtherButtons(string buttonType)
    {
        switch (buttonType)
        {
            case "Try Again":
                levelLoader.LoadNextScene("LEVEL1");
                break;

            case "Main Menu":
                levelLoader.LoadNextScene("Menu");
                break;
        }
    }

    private IEnumerator Transition(bool showStats)
    {
        isTransitioning = true;

        if (showStats)
        {
            int kills = ReadKills();
            float elapsed = gameManager != null ? gameManager.RunTime : 0f;
            statsText.text = $"Kills: {kills}\n" +
                $"Total Time: {FormatTime(elapsed)}";
        }

        statsText.gameObject.SetActive(true);
        if (currentText != null)
            currentText.gameObject.SetActive(true);

        float fromAlpha = showStats ? 0f : 1f;
        float toAlpha = showStats ? 1f : 0f;

        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(timer / fadeDuration);
            float statsAlpha = Mathf.Lerp(fromAlpha, toAlpha, progress);

            statsGroup.alpha = statsAlpha;
            if (currentGroup != null)
                currentGroup.alpha = 1f - statsAlpha;

            yield return null;
        }

        statsGroup.alpha = toAlpha;
        if (currentGroup != null)
            currentGroup.alpha = 1f - toAlpha;

        statsText.gameObject.SetActive(showStats);
        if (currentText != null)
            currentText.gameObject.SetActive(!showStats);

        fadeRoutine = null;
        isTransitioning = false;
    }

    private int ReadKills()
    {
        if (killsSourceText == null) return 0;

        Match match = Regex.Match(killsSourceText.text, @"\d+");
        return match.Success && int.TryParse(match.Value, out int kills) ? kills : 0;
    }

    

    private string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        int hours = total / 3600;
        int minutes = (total % 3600) / 60;
        int secs = total % 60;

        return $"{hours}h{minutes:00}m{secs:00}s";
    }

    private CanvasGroup GetCanvasGroup(TMP_Text text)
    {
        if (text == null) return null;

        CanvasGroup group = text.GetComponent<CanvasGroup>();
        if (group == null)
            group = text.gameObject.AddComponent<CanvasGroup>();

        return group;
    }
}
