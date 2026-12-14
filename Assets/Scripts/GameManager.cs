using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    [Header("Death Transition")]
    [SerializeField] private AudioClip deathSound;
    [SerializeField, Range(0f, 1f)] private float deathVolume = 1f;
    [SerializeField] private float flashDuration = 0.1f;
    [SerializeField] private float coveredPause = 0.2f;
    [SerializeField] private float fadeDuration = 1.2f;

    [Header("Events")]
    public UnityEvent onDeathStarted;
    public UnityEvent onScreenCovered;

    [Header("IMPORTANT COMPONENTS IN GAME")]
    public PlayerController playerController;

    public float RunTime { get; private set; }
    public bool IsRunning { get; private set; }

    private CanvasGroup flashGroup;
    private bool isTransitioning;

    private void Awake()
    {
        CreateFlash();
    }

    private void Start()
    {
        StartRun();
    }

    private void Update()
    {
        if (IsRunning)
            RunTime += Time.deltaTime;
    }

    public void StartRun()
    {
        RunTime = 0f;
        IsRunning = true;
        Debug.Log("Run iniciada.");
    }

    public void StopRun()
    {
        IsRunning = false;
    }

    private void CreateFlash()
    {
        GameObject canvasObject = new GameObject("TransitionCanvas");
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        canvasObject.AddComponent<CanvasScaler>();

        GameObject imageObject = new GameObject("Flash");
        imageObject.transform.SetParent(canvasObject.transform, false);

        Image image = imageObject.AddComponent<Image>();
        image.color = Color.white;
        image.raycastTarget = false;

        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        flashGroup = imageObject.AddComponent<CanvasGroup>();
        flashGroup.alpha = 0f;
        flashGroup.blocksRaycasts = false;
        flashGroup.interactable = false;
    }

    public void StartDeath()
    {
        if (isTransitioning) return;

        StopRun();
        StartCoroutine(DeathTransition());
    }

    private IEnumerator DeathTransition()
    {
        isTransitioning = true;

        onDeathStarted?.Invoke();

        if (deathSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySound(0, deathSound, deathVolume, 0f);

        float timer = 0f;
        while (timer < flashDuration)
        {
            timer += Time.unscaledDeltaTime;
            flashGroup.alpha = Mathf.Clamp01(timer / flashDuration);
            yield return null;
        }
        flashGroup.alpha = 1f;

        onScreenCovered?.Invoke();

        yield return new WaitForSecondsRealtime(coveredPause);

        timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            flashGroup.alpha = 1f - Mathf.Clamp01(timer / fadeDuration);
            yield return null;
        }
        flashGroup.alpha = 0f;

        isTransitioning = false;
    }

    private void FreezeGame()
    {

    }
}
