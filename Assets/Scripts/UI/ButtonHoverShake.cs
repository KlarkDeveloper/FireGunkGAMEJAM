using System.Collections;
using UnityEngine;

public class ButtonHoverShake : MonoBehaviour
{
    [Header("Escala")]
    [SerializeField] private float hoverScale = 1.15f;
    [SerializeField] private float speed = 12f;

    [Header("Temblor")]
    [Tooltip("Distancia máxima (en píxeles) que se mueve el botón al temblar.")]
    [SerializeField] private float shakeAmount = 4f;

    private RectTransform rect;
    private Vector3 baseScale;
    private Vector2 basePosition;
    private Coroutine routine;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        baseScale = rect.localScale;
        basePosition = rect.anchoredPosition;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        routine = null;
        ResetTransform();
    }

    public void OnHoverEnter()
    {
        if (routine != null)
            StopCoroutine(routine);

        routine = StartCoroutine(HoverRoutine());
    }

    public void OnHoverExit()
    {
        if (routine != null)
            StopCoroutine(routine);

        routine = StartCoroutine(ReturnRoutine());
    }

    private IEnumerator HoverRoutine()
    {
        Vector3 targetScale = baseScale * hoverScale;

        while (true)
        {
            float t = Mathf.Clamp01(speed * Time.unscaledDeltaTime);

            rect.localScale = Vector3.Lerp(rect.localScale, targetScale, t);
            rect.anchoredPosition = basePosition + Random.insideUnitCircle * shakeAmount;

            yield return null;
        }
    }

    private IEnumerator ReturnRoutine()
    {
        while (Vector3.Distance(rect.localScale, baseScale) > 0.001f ||
               Vector2.Distance(rect.anchoredPosition, basePosition) > 0.1f)
        {
            float t = Mathf.Clamp01(speed * Time.unscaledDeltaTime);

            rect.localScale = Vector3.Lerp(rect.localScale, baseScale, t);
            rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, basePosition, t);

            yield return null;
        }

        ResetTransform();
        routine = null;
    }

    private void ResetTransform()
    {
        rect.localScale = baseScale;
        rect.anchoredPosition = basePosition;
    }
}
