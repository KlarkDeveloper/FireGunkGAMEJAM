using UnityEngine;

public enum LookAxis
{
    X,   
    Y,   
    Z   
}

public class LookAtPlayerX : MonoBehaviour
{
    [Header("Objetivo")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private Transform target;
    [SerializeField] private float targetHeightOffset = 1f;

    [Header("Rotación")]
    [SerializeField] private LookAxis rotationAxis = LookAxis.Y;
    [Min(0f)][SerializeField] private float rotationSpeed = 360f;  
    [SerializeField] private bool invert = false;
    [SerializeField] private float angleOffset = 0f;

    [Header("Límites (opcional)")]
    [SerializeField] private bool useLimits = false;
    [Range(-180f, 180f)][SerializeField] private float minAngle = -60f;
    [Range(-180f, 180f)][SerializeField] private float maxAngle = 60f;

    private Vector3 baseEuler;    
    private LookAxis activeAxis;
    private float currentAngle;
    private float retryTimer;

    private void Start()
    {
        baseEuler = transform.localEulerAngles;
        activeAxis = rotationAxis;
        currentAngle = GetBaseAngle(activeAxis);
        FindPlayer();
    }

    private void OnValidate()
    {
        if (maxAngle < minAngle) maxAngle = minAngle;
    }

    
    private void LateUpdate()
    {
        if (target == null)
        {
            retryTimer -= Time.deltaTime;
            if (retryTimer > 0f) return;

            retryTimer = 0.5f;
            FindPlayer();
            if (target == null) return;
        }

        if (activeAxis != rotationAxis)
        {
            activeAxis = rotationAxis;
            currentAngle = GetBaseAngle(activeAxis);
        }

        Vector3 worldDir = (target.position + Vector3.up * targetHeightOffset) - transform.position;
        if (worldDir.sqrMagnitude < 0.0001f) return;

        Transform parent = transform.parent;
        Quaternion parentRot = parent != null ? parent.rotation : Quaternion.identity;

        Quaternion frame;
        switch (activeAxis)
        {
            case LookAxis.X: frame = parentRot * Quaternion.Euler(0f, baseEuler.y, 0f); break;
            case LookAxis.Y: frame = parentRot; break;
            default:         frame = parentRot * Quaternion.Euler(baseEuler.x, baseEuler.y, 0f); break;
        }

        Vector3 d = Quaternion.Inverse(frame) * worldDir;

        float targetAngle;
        switch (activeAxis)
        {
            case LookAxis.X: targetAngle = Mathf.Atan2(-d.y, d.z) * Mathf.Rad2Deg; break; // + = mirar abajo
            case LookAxis.Y: targetAngle = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; break;  // + = girar a la derecha
            default:         targetAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; break;  // + = antihorario
        }

        if (invert) targetAngle = -targetAngle;
        targetAngle += angleOffset;
        targetAngle = Mathf.DeltaAngle(0f, targetAngle);

        if (useLimits) targetAngle = Mathf.Clamp(targetAngle, minAngle, maxAngle);

        currentAngle = rotationSpeed <= 0f
            ? targetAngle
            : Mathf.MoveTowardsAngle(currentAngle, targetAngle, rotationSpeed * Time.deltaTime);

        Vector3 euler = baseEuler;
        switch (activeAxis)
        {
            case LookAxis.X: euler.x = currentAngle; break;
            case LookAxis.Y: euler.y = currentAngle; break;
            default:         euler.z = currentAngle; break;
        }

        transform.localRotation = Quaternion.Euler(euler);
    }

    private float GetBaseAngle(LookAxis axis)
    {
        float raw = axis == LookAxis.X ? baseEuler.x : axis == LookAxis.Y ? baseEuler.y : baseEuler.z;
        return Mathf.DeltaAngle(0f, raw);
    }

    private void FindPlayer()
    {
        if (target != null) return;

        GameObject playerObj = GameObject.FindGameObjectWithTag(playerTag);
        if (playerObj != null)
            target = playerObj.transform;
    }
}
