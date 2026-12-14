using UnityEngine;
using TMPro;
[RequireComponent(typeof(TMP_Text))]
public class DamageNumber : MonoBehaviour
{
    [Header("Movimiento")]
    public float riseSpeed = 1.8f;
    public float riseDeceleration = 2.5f; 
    public float lifetime = 1f;
    [Header("Escala (entrada y salida)")]
    public float startScale = 0.3f;
    public float punchScale = 1.2f;   
    public float popDuration = 0.1f;  
    public float endScale = 0.5f;     
    [Header("Fade")]
    public float fadeInDuration = 0.08f;  
    public float fadeOutDuration = 0.35f; 
    private TMP_Text text;
    private Camera cam;
    private Vector3 velocity;
    private Color baseColor;
    private float timer;

    public void SetDamage(float damage, bool isHeadshot = false)
    {
        if (text == null) text = GetComponent<TMP_Text>();
        text.text = Mathf.RoundToInt(damage).ToString();

        if (isHeadshot)
            baseColor = Color.yellow;
    }
    private void Awake()
    {
        text = GetComponent<TMP_Text>();
        cam = Camera.main;
        baseColor = text.color;
        velocity = Vector3.up * riseSpeed;
        transform.localScale = Vector3.one * startScale;
        SetAlpha(0f); 
    }
    private void Update()
    {
        timer += Time.deltaTime;
        velocity.y -= riseDeceleration * Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        if (cam != null)
            transform.rotation = cam.transform.rotation;
        transform.localScale = Vector3.one * CalculateScale();
        SetAlpha(CalculateAlpha());
        if (timer >= lifetime)
            Destroy(gameObject);
    }
    private float CalculateScale()
    {
        if (timer < popDuration)
        {
            float t = Ease01(timer / popDuration);
            return Mathf.LerpUnclamped(startScale, punchScale, t);
        }

        float settleEnd = popDuration * 2f;
        if (timer < settleEnd)
        {
            float t = Ease01((timer - popDuration) / popDuration);
            return Mathf.Lerp(punchScale, 1f, t);
        }
      
        float fadeOutStart = lifetime - fadeOutDuration;
        if (timer > fadeOutStart)
        {
            float t = Ease01((timer - fadeOutStart) / fadeOutDuration);
            return Mathf.Lerp(1f, endScale, t);
        }
       
        return 1f;
    }
    private float CalculateAlpha()
    {

        if (timer < fadeInDuration)
            return Ease01(timer / fadeInDuration);
       
        float fadeOutStart = lifetime - fadeOutDuration;
        if (timer > fadeOutStart)
            return 1f - Ease01((timer - fadeOutStart) / fadeOutDuration);
     
        return 1f;
    }
    private static float Ease01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t); 
    }
    private void SetAlpha(float alpha)
    {
        Color c = baseColor;
        c.a = alpha;
        text.color = c;
    }
}
