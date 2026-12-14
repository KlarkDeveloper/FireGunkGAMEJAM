using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class EnemyHitFeedback : MonoBehaviour
{
    [Header("Hit Flash")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.5f, 0.5f, 1f);
    [Min(0f)][SerializeField] private float hitFlashDuration = 0.1f;

    [Header("Número de daño")]
    [SerializeField] private DamageNumber damageNumberPrefab;
    [Tooltip("Punto por defecto para el número de daño cuando no hay punto de impacto. Si está vacío, se usa el centro del enemigo.")]
    [SerializeField] private Transform damageNumberSpawnPoint;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Standard

    private readonly List<Renderer> renderers = new List<Renderer>();
    private MaterialPropertyBlock block;
    private Coroutine flashRoutine;
    private bool tintActive;
    private Color tintColor;

    public Vector3 DefaultDamagePoint =>
        damageNumberSpawnPoint != null ? damageNumberSpawnPoint.position : transform.position + Vector3.up * 0.5f;

    private void Awake()
    {
        block = new MaterialPropertyBlock();

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            renderers.Add(r);
        }
    }

    public void PlayHitFlash()
    {
        if (!isActiveAndEnabled) return;

        if (flashRoutine != null)
            StopCoroutine(flashRoutine);

        flashRoutine = StartCoroutine(FlashRoutine());
    }

    public void SetTint(Color color)
    {
        tintActive = true;
        tintColor = color;
        if (flashRoutine == null)
            ApplyColor(color);
    }

    public void ClearTint()
    {
        tintActive = false;
        if (flashRoutine == null)
            ClearColor();
    }

    public void SpawnDamageNumber(float damage, Vector3 point, bool isHeadshot)
    {
        if (damageNumberPrefab == null) return;

        DamageNumber instance = Instantiate(damageNumberPrefab, point, Quaternion.identity);
        instance.SetDamage(damage, isHeadshot);
    }

    private IEnumerator FlashRoutine()
    {
        ApplyColor(hitFlashColor);
        yield return new WaitForSeconds(hitFlashDuration);
        flashRoutine = null;

        if (tintActive)
            ApplyColor(tintColor);
        else
            ClearColor();
    }

    private void ApplyColor(Color color)
    {
        if (block == null) return;

        block.Clear();
        block.SetColor(BaseColorId, color);
        block.SetColor(ColorId, color);

        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] != null)
                renderers[i].SetPropertyBlock(block);
        }
    }

    private void ClearColor()
    {
        if (block == null) return;

        block.Clear();
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] != null)
                renderers[i].SetPropertyBlock(block);
        }
    }
}
