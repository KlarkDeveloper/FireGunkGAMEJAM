using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;

public class PlayerHealth : MonoBehaviour
{
    [Header("Vida")]
    public int defaultMaxHealth = 100;
    public int currentHealth;

    [Header("Life Steal")]
    [Tooltip("% de la vida del enemigo que recuperas al matarlo. 0 = desactivado")]
    [Range(0f, 100f)] public int lifeStealPercent = 0;

    private float lifeStealBuffer;

    [Header("Escudo")]
    [SerializeField, Min(0)] private int maxShield = 50;
    [SerializeField, Min(0)] private int currentShield = 0;

    [Header("Regeneración del escudo")]
    [Tooltip("Segundos sin recibir daño antes de que el escudo empiece a regenerar")]
    public float shieldRegenDelay = 3f;

    [Tooltip("Segundos entre cada punto de escudo recuperado")]
    public float shieldRegenInterval = 0.2f;

    private float shieldRegenTimer;

    [Header("UI - Escudo")]
    [Tooltip("Objeto padre de la UI del escudo. Se oculta cuando es 0. NO debe ser el objeto que tiene este script")]
    public GameObject shieldUI;
    public Image shieldBarImage;
    public TMP_Text shieldText;
    public float shieldBarSpeed = 3f;

    public int CurrentShield
    {
        get => currentShield;
        set => currentShield = Mathf.Clamp(value, 0, maxShield);
    }

    public int MaxShield
    {
        get => maxShield;
        set
        {
            maxShield = Mathf.Max(0, value);
            CurrentShield = currentShield;
        }
    }

    public bool HasShield => currentShield > 0;

    [Header("UI - Texto de vida")]
    [Tooltip("Texto que muestra la vida actual")]
    public TMP_Text healthText;

    [Header("Regeneración automática")]
    [Tooltip("Segundos sin recibir daño antes de empezar a regenerar")]
    public int regenerationDelay = 3;

    [Tooltip("Vida recuperada en cada intervalo")]
    public int regenerationAmount = 1;

    [Tooltip("Segundos entre cada recuperación de vida")]
    public float regenerationInterval = 3f;

    private float timeSinceLastDamage;
    private float regenerationTimer;

    [Header("UI - Barra de vida")]
    public Image healthBarImage;
    public Image damageFlashImage;

    public Color damageFlashColor = new Color(1f, 0.55f, 0f);

    public float healthBarSmoothDuration = 0.35f;
    public float damageFlashDelay = 0.4f;
    public float damageFlashCatchUpDuration = 0.3f;

    [Header("Camera Shake al recibir daño")]
    public float damageShakeMinMagnitude = 0.06f;
    public float damageShakeMaxMagnitude = 0.35f;
    public float damageShakeMinDuration = 0.12f;
    public float damageShakeMaxDuration = 0.3f;
    public float damageForMaxShake = 40f;

    [Header("Sonidos de daño")]
    [Tooltip("Se elige uno al azar cada vez que baja la vida (no el escudo)")]
    [SerializeField] private AudioClip[] damageSounds;
    [Range(0f, 1f)][SerializeField] private float damageSoundVolume = 1f;
    [Tooltip("Segundos mínimos entre sonidos, para que muchos enemigos pegando a la vez no saturen")]
    [Min(0f)][SerializeField] private float damageSoundCooldown = 0.1f;

    private int lastDamageSoundIndex = -1;
    private float nextDamageSoundTime;

    [Header("Vignette por poca vida")]
    [Tooltip("Volume global con un override de Vignette en su profile")]
    [SerializeField] private Volume vignetteVolume;
    [SerializeField] private Color vignetteDamageColor = new Color(0.75f, 0f, 0f, 1f);
    [Tooltip("Por debajo de esta fracción de vida empieza el efecto (0.7 = 70%)")]
    [Range(0.05f, 1f)][SerializeField] private float vignetteStartHealthFraction = 0.7f;
    [Tooltip("Intensidad que se suma a la normal con la vida en 0. Es el límite del efecto")]
    [Range(0f, 1f)][SerializeField] private float vignetteExtraIntensity = 0.3f;
    [Tooltip("Qué tan rápido cambia el efecto al perder o recuperar vida")]
    [Min(0.1f)][SerializeField] private float vignetteBlendSpeed = 3f;

    private Vignette vignette;
    private Color vignetteBaseColor;
    private float vignetteBaseIntensity;
    private float vignetteBlend;

    [Header("GeneralBar - Pulso al recibir daño")]
    public RectTransform generalBar;
    public float pulseScaleAmount = 0.1f;
    public float pulseGrowDuration = 0.08f;
    public float pulseShrinkDuration = 0.15f;

    [Header("Evento de muerte")]
    public UnityEvent OnDeath;

    private Coroutine healthBarRoutine;
    private Coroutine damageFlashRoutine;
    private Coroutine pulseRoutine;

    private Vector3 generalBarBaseScale = Vector3.one;
    private bool isDead;

    private void Awake()
    {
        currentHealth = Mathf.Clamp(
            currentHealth <= 0 ? defaultMaxHealth : currentHealth,
            0,
            defaultMaxHealth
        );

        float fraction = GetHealthFraction();

        if (healthBarImage != null)
            healthBarImage.fillAmount = fraction;

        if (damageFlashImage != null)
        {
            damageFlashImage.fillAmount = fraction;
            damageFlashImage.color = damageFlashColor;
        }

        if (generalBar != null)
            generalBarBaseScale = generalBar.localScale;

        UpdateHealthText();

        CurrentShield = currentShield;
        UpdateShieldUI(1f);

        SetupVignette();
        UpdateVignette(1f);
    }

    private void Update()
    {
        CurrentShield = currentShield;
        UpdateShieldUI(shieldBarSpeed * Time.deltaTime);
        UpdateVignette(vignetteBlendSpeed * Time.deltaTime);

        if (isDead)
            return;

        timeSinceLastDamage += Time.deltaTime;

        RegenerateHealth();
        RegenerateShield();
    }

    private void SetupVignette()
    {
        if (vignetteVolume == null || vignetteVolume.profile == null)
            return;

        if (!vignetteVolume.profile.TryGet(out vignette))
        {
            Debug.LogWarning($"{name}: el Volume asignado no tiene un override de Vignette.");
            return;
        }

        vignette.active = true;
        vignetteBaseColor = vignette.color.value;
        vignetteBaseIntensity = vignette.intensity.value;
    }

    private void UpdateVignette(float step)
    {
        if (vignette == null)
            return;

        float target = Mathf.InverseLerp(vignetteStartHealthFraction, 0f, GetHealthFraction());
        vignetteBlend = Mathf.MoveTowards(vignetteBlend, target, step);

        float maxIntensity = Mathf.Clamp01(vignetteBaseIntensity + vignetteExtraIntensity);

        vignette.color.Override(Color.Lerp(vignetteBaseColor, vignetteDamageColor, vignetteBlend));
        vignette.intensity.Override(Mathf.Lerp(vignetteBaseIntensity, maxIntensity, vignetteBlend));
    }

    private void RegenerateHealth()
    {
        if (currentHealth >= defaultMaxHealth ||
            timeSinceLastDamage < regenerationDelay)
            return;

        regenerationTimer += Time.deltaTime;

        if (regenerationTimer >= regenerationInterval)
        {
            regenerationTimer -= regenerationInterval;
            Heal(regenerationAmount);
        }
    }

    private void RegenerateShield()
    {
        if (currentShield >= maxShield ||
            timeSinceLastDamage < shieldRegenDelay)
        {
            shieldRegenTimer = 0f;
            return;
        }

        shieldRegenTimer += Time.deltaTime;

        if (shieldRegenTimer >= shieldRegenInterval)
        {
            shieldRegenTimer -= shieldRegenInterval;
            CurrentShield += 1;
        }
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || isDead)
            return;

        timeSinceLastDamage = 0f;
        regenerationTimer = 0f;
        shieldRegenTimer = 0f;

        PlayDamageFeedback(amount);

        if (HasShield)
        {
            CurrentShield -= amount;
            return;
        }

        currentHealth = Mathf.Clamp(
            currentHealth - amount,
            0,
            defaultMaxHealth
        );

        UpdateHealthText();
        PlayDamageSound();

        if (damageFlashImage != null && healthBarImage != null)
            damageFlashImage.fillAmount = healthBarImage.fillAmount;

        if (healthBarRoutine != null)
            StopCoroutine(healthBarRoutine);

        healthBarRoutine = StartCoroutine(SmoothHealthBar());

        if (damageFlashRoutine != null)
            StopCoroutine(damageFlashRoutine);

        damageFlashRoutine = StartCoroutine(DelayedDamageFlash());

        if (currentHealth <= 0)
            Die();
    }

    private void PlayDamageSound()
    {
        if (damageSounds == null || damageSounds.Length == 0)
            return;

        if (SoundManager.Instance == null || Time.time < nextDamageSoundTime)
            return;

        int index = Random.Range(0, damageSounds.Length);

        if (damageSounds.Length > 1 && index == lastDamageSoundIndex)
            index = (index + 1) % damageSounds.Length;

        lastDamageSoundIndex = index;
        nextDamageSoundTime = Time.time + damageSoundCooldown;

        SoundManager.Instance.PlaySound(SoundCategory.SFX, damageSounds[index], damageSoundVolume);
    }

    public void ApplyLifeSteal(int enemyMaxLife)
    {
        if (isDead || lifeStealPercent <= 0f || enemyMaxLife <= 0)
            return;

        if (currentHealth >= defaultMaxHealth)
        {
            lifeStealBuffer = 0f;
            return;
        }

        lifeStealBuffer += enemyMaxLife * lifeStealPercent / 100f;

        int healAmount = Mathf.FloorToInt(lifeStealBuffer + 0.0001f);

        if (healAmount <= 0)
            return;

        lifeStealBuffer -= healAmount;
        Heal(healAmount);
    }

    public void AddShield(int amount)
    {
        if (amount > 0 && !isDead)
            CurrentShield += amount;
    }

    public void FillShield()
    {
        if (!isDead)
            CurrentShield = maxShield;
    }

    public void RemoveShield()
    {
        CurrentShield = 0;
    }

    private void UpdateShieldUI(float step)
    {
        float target = maxShield > 0 ? (float)currentShield / maxShield : 0f;
        bool visible = HasShield;

        if (shieldBarImage != null)
        {
            shieldBarImage.fillAmount = Mathf.MoveTowards(
                shieldBarImage.fillAmount,
                target,
                step
            );

            visible |= shieldBarImage.fillAmount > 0f;
        }

        if (shieldText != null)
            shieldText.SetText("{0}", currentShield);

        if (shieldUI != null && shieldUI.activeSelf != visible)
            shieldUI.SetActive(visible);
    }

    private void PlayDamageFeedback(int amount)
    {
        float shakeT = damageForMaxShake > 0f
            ? Mathf.Clamp01(amount / damageForMaxShake)
            : 1f;

        float shakeMagnitude = Mathf.Lerp(
            damageShakeMinMagnitude,
            damageShakeMaxMagnitude,
            shakeT
        );

        float shakeDuration = Mathf.Lerp(
            damageShakeMinDuration,
            damageShakeMaxDuration,
            shakeT
        );

        CameraShakeEvents.Trigger(shakeMagnitude, shakeDuration);

        RestartPulse();
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || isDead)
            return;

        currentHealth = Mathf.Clamp(
            currentHealth + amount,
            0,
            defaultMaxHealth
        );

        UpdateHealthText();

        if (healthBarRoutine != null)
        {
            StopCoroutine(healthBarRoutine);
            healthBarRoutine = null;
        }

        if (damageFlashRoutine != null)
        {
            StopCoroutine(damageFlashRoutine);
            damageFlashRoutine = null;
        }

        float fraction = GetHealthFraction();

        if (healthBarImage != null)
            healthBarImage.fillAmount = fraction;

        if (damageFlashImage != null)
            damageFlashImage.fillAmount = fraction;
    }

    public void UpdateHealthText()
    {
        if (healthText == null)
            return;

        healthText.text = $"{currentHealth}";
    }

    private IEnumerator SmoothHealthBar()
    {
        float startFill = healthBarImage != null
            ? healthBarImage.fillAmount
            : GetHealthFraction();

        float targetFill = GetHealthFraction();
        float t = 0f;

        while (t < healthBarSmoothDuration)
        {
            t += Time.deltaTime;

            float lerp = Ease01(t / healthBarSmoothDuration);

            if (healthBarImage != null)
                healthBarImage.fillAmount = Mathf.Lerp(
                    startFill,
                    targetFill,
                    lerp
                );

            yield return null;
        }

        if (healthBarImage != null)
            healthBarImage.fillAmount = targetFill;

        healthBarRoutine = null;
    }

    private IEnumerator DelayedDamageFlash()
    {
        yield return new WaitForSeconds(damageFlashDelay);

        float startFill = damageFlashImage != null
            ? damageFlashImage.fillAmount
            : GetHealthFraction();

        float targetFill = GetHealthFraction();
        float t = 0f;

        while (t < damageFlashCatchUpDuration)
        {
            t += Time.deltaTime;

            float lerp = Ease01(t / damageFlashCatchUpDuration);

            if (damageFlashImage != null)
                damageFlashImage.fillAmount = Mathf.Lerp(
                    startFill,
                    targetFill,
                    lerp
                );

            yield return null;
        }

        if (damageFlashImage != null)
            damageFlashImage.fillAmount = targetFill;

        damageFlashRoutine = null;
    }

    private void RestartPulse()
    {
        if (generalBar == null)
            return;

        if (pulseRoutine != null)
            StopCoroutine(pulseRoutine);

        pulseRoutine = StartCoroutine(PulseGeneralBar());
    }

    private IEnumerator PulseGeneralBar()
    {
        Vector3 targetScale =
            generalBarBaseScale * (1f + pulseScaleAmount);

        float t = 0f;

        while (t < pulseGrowDuration)
        {
            t += Time.deltaTime;

            generalBar.localScale = Vector3.Lerp(
                generalBarBaseScale,
                targetScale,
                Ease01(t / pulseGrowDuration)
            );

            yield return null;
        }

        generalBar.localScale = targetScale;

        t = 0f;

        while (t < pulseShrinkDuration)
        {
            t += Time.deltaTime;

            generalBar.localScale = Vector3.Lerp(
                targetScale,
                generalBarBaseScale,
                Ease01(t / pulseShrinkDuration)
            );

            yield return null;
        }

        generalBar.localScale = generalBarBaseScale;
        pulseRoutine = null;
    }

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;

        OnDeath?.Invoke();
    }

    private float GetHealthFraction()
    {
        return defaultMaxHealth > 0
            ? (float)currentHealth / defaultMaxHealth
            : 0f;
    }

    private static float Ease01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
