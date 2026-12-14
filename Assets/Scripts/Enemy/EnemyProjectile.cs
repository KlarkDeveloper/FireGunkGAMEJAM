using UnityEngine;

public class EnemyProjectile : MonoBehaviour
{
    [SerializeField] private LayerMask hitMask = ~0;
    [Min(0.01f)][SerializeField] private float radius = 0.15f;
    [SerializeField] private GameObject impactPrefab;
    [Min(0f)][SerializeField] private float impactLifetime = 1.5f;
    [Min(0.1f)][SerializeField] private float fallbackLifetime = 5f;

    private static readonly RaycastHit[] hitBuffer = new RaycastHit[8];

    private int damage;
    private float speed;
    private float maxDistance;
    private float traveled;
    private float aliveTime;
    private bool initialized;

    public void Initialize(int projectileDamage, int projectileSpeed, float maxTravelDistance)
    {
        damage = projectileDamage;
        speed = projectileSpeed;
        maxDistance = maxTravelDistance;
        traveled = 0f;
        initialized = true;
    }

    private void Update()
    {
        aliveTime += Time.deltaTime;

        if (!initialized)
        {
            if (aliveTime >= fallbackLifetime) Destroy(gameObject);
            return;
        }

        float step = speed * Time.deltaTime;
        Vector3 direction = transform.forward;

        if (TryGetHit(direction, step, out RaycastHit hit))
        {
            OnHit(hit);
            return;
        }

        transform.position += direction * step;
        traveled += step;

        if (traveled >= maxDistance)
            Destroy(gameObject);
    }

    private bool TryGetHit(Vector3 direction, float distance, out RaycastHit closest)
    {
        closest = default;
        int count = Physics.SphereCastNonAlloc(transform.position, radius, direction, hitBuffer, distance, hitMask, QueryTriggerInteraction.Ignore);

        bool found = false;
        float best = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider col = hitBuffer[i].collider;
            if (col == null) continue;
            if (col.transform.IsChildOf(transform)) continue; // su propio collider, si tuviera
            if (IsEnemyCollider(col)) continue;

            if (hitBuffer[i].distance < best)
            {
                best = hitBuffer[i].distance;
                closest = hitBuffer[i];
                found = true;
            }
        }

        return found;
    }

    private void OnHit(RaycastHit hit)
    {
        PlayerHealth playerHealth = FindPlayerHealth(hit.collider);
        if (playerHealth != null)
            playerHealth.TakeDamage(damage);

        if (impactPrefab != null)
        {
            // distance 0 = el proyectil ya estaba tocando el collider al empezar el frame.
            Vector3 point = hit.distance > 0f ? hit.point : transform.position;
            Quaternion rotation = hit.normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(hit.normal) : Quaternion.identity;
            GameObject fx = Instantiate(impactPrefab, point, rotation);
            Destroy(fx, impactLifetime);
        }

        Destroy(gameObject);
    }

    public static bool IsEnemyCollider(Collider col)
    {
        return col.GetComponentInParent<IEnemyStats>() != null;
    }

    public static PlayerHealth FindPlayerHealth(Collider col)
    {
        Transform t = col.transform;
        while (t != null)
        {
            PlayerHealth health = t.GetComponent<PlayerHealth>();
            if (health != null) return health;

            if (t.CompareTag("Player"))
                return t.GetComponentInChildren<PlayerHealth>();

            t = t.parent;
        }
        return null;
    }
}
