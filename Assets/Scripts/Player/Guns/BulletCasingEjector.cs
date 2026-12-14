using UnityEngine;
using UnityEngine.Pool;

public sealed class BulletCasingEjector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BulletCasing casingPrefab;
    [SerializeField] private Transform ejectionPoint;
    [Tooltip("Debe estar fuera de la jerarquía de la cámara.")]
    [SerializeField] private Transform casingContainer;

    [Header("Pool")]
    [SerializeField, Min(1)] private int initialPoolSize = 8;
    [SerializeField, Min(1)] private int maxPoolSize = 32;

    [Header("Launch")]
    [SerializeField] private Vector2 horizontalSpeedRange = new Vector2(1.5f, 3.5f);
    [SerializeField] private Vector2 verticalSpeedRange = new Vector2(1.5f, 3.5f);
    [SerializeField, Range(0f, 1f)] private float leftEjectionChance = 0.08f;
    [SerializeField, Min(0f)] private float fadeDuration = 0.35f;

    [Header("Fake Gravity")]
    [SerializeField, Min(0f)] private float gravityStrength = 8f;

    [Header("Random Rotation")]
    [SerializeField] private Vector2 rotationSpeedRange = new Vector2(360f, 900f);
    [SerializeField] private Vector2 lifetimeRange = new Vector2(1.2f, 1.8f);

    private ObjectPool<BulletCasing> pool;

    private void Awake()
    {
        if (casingPrefab == null || ejectionPoint == null)
        {
            Debug.LogError(
                $"{nameof(BulletCasingEjector)} necesita un prefab y un punto de eyección.",
                this);

            enabled = false;
            return;
        }

        if (casingContainer == null)
            casingContainer = transform;

        if (casingContainer.IsChildOf(ejectionPoint))
        {
            Debug.LogError(
                "Casing Container no debe ser hijo del Ejection Point ni de la cámara. " +
                "Usa un objeto independiente en la escena.",
                this);

            enabled = false;
            return;
        }

        int capacity = Mathf.Max(1, initialPoolSize);
        int poolLimit = Mathf.Max(capacity, maxPoolSize);

        pool = new ObjectPool<BulletCasing>(
            CreateCasing,
            OnTakeFromPool,
            OnReturnToPool,
            OnDestroyPooledObject,
            collectionCheck: true,
            defaultCapacity: capacity,
            maxSize: poolLimit);
    }

    private BulletCasing CreateCasing()
    {
        BulletCasing casing = Instantiate(casingPrefab, casingContainer);

        casing.transform.localScale = Vector3.one * 0.5f;
        casing.Initialize(ReturnCasingToPool);
        casing.gameObject.SetActive(false);

        return casing;
    }

    /// <summary>
    /// Llamar cuando el arma efectivamente dispara.
    /// </summary>
    public void Eject()
    {
        if (pool == null || !isActiveAndEnabled)
            return;

        BulletCasing casing = pool.Get();

        Transform point = ejectionPoint;

        // Captura los ejes ahora. El casquillo no dependerá de la cámara
        // después de este momento.
        Vector3 right = point.right;
        Vector3 up = point.up;
        Vector3 forward = point.forward;

        float horizontalSpeed = Random.Range(
            horizontalSpeedRange.x,
            horizontalSpeedRange.y);

        // Normalmente sale hacia un lado; ocasionalmente, hacia el otro.
        if (Random.value < leftEjectionChance)
            horizontalSpeed *= -1f;

        float verticalSpeed = Random.Range(
            verticalSpeedRange.x,
            verticalSpeedRange.y);

        float rotationSpeed = Random.Range(
            rotationSpeedRange.x,
            rotationSpeedRange.y);

        if (Random.value < 0.5f)
            rotationSpeed *= -1f;

        float lifetime = Random.Range(
            lifetimeRange.x,
            lifetimeRange.y);

        casing.Launch(
            point.position,
            point.rotation,
            right,
            up,
            forward,
            horizontalSpeed,
            verticalSpeed,
            gravityStrength,
            rotationSpeed,
            lifetime,
            fadeDuration);
    }

    private void ReturnCasingToPool(BulletCasing casing)
    {
        if (pool != null)
            pool.Release(casing);
        else if (casing != null)
            Destroy(casing.gameObject);
    }

    private void OnTakeFromPool(BulletCasing casing)
    {
        casing.gameObject.SetActive(true);
    }

    private void OnReturnToPool(BulletCasing casing)
    {
        casing.gameObject.SetActive(false);
    }

    private void OnDestroyPooledObject(BulletCasing casing)
    {
        if (casing != null)
            Destroy(casing.gameObject);
    }

    private void OnDestroy()
    {
        pool?.Dispose();
    }
}