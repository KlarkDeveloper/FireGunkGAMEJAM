using System.Collections;
using UnityEngine;
using UnityEngine.AI;


[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(EnemyHitFeedback))]
public class FlyingEnemyAI : MonoBehaviour, IDamageable, IEnemyStats, IHitReceiver
{
    private enum MoveMode { Approach, Reposition, Retreat }

    [Header("Referencias")]
    [SerializeField] private Transform player;  
    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private EnemyProjectile projectilePrefab;   
    [SerializeField] private GameObject xpPoint;
    [SerializeField] private GameObject coinPoint;
       
    public int life = 12;

    [Header("Vuelo")]
    [Min(0.1f)][SerializeField] private float flySpeed = 4.5f;
    [Min(0.1f)][SerializeField] private float acceleration = 10f;
    [Min(0.5f)][SerializeField] private float minHeight = 2.5f; 
    [Min(0.5f)][SerializeField] private float maxHeight = 5.5f;
    [SerializeField] private Vector2 heightChangeInterval = new Vector2(1.5f, 3.5f);   
    [Min(0.05f)][SerializeField] private float heightSmoothTime = 0.8f;
    [Min(0f)][SerializeField] private float bobAmplitude = 0.15f;
    [Min(0f)][SerializeField] private float bobFrequency = 1.5f;
    [Min(0.1f)][SerializeField] private float turnSpeed = 8f;
    [SerializeField] private LayerMask ceilingMask = 0;
    [Min(0f)][SerializeField] private float ceilingClearance = 0.6f;

    [Header("Estabilidad sobre rampas")]    
    [SerializeField] private bool forceKinematicRigidbody = true;  
    [SerializeField] private bool useObstacleAvoidance = false;    
    [Min(0f)][SerializeField] private float groundHeightSmoothTime = 0.15f;   
    [Min(0f)][SerializeField] private float minDestinationDistance = 1.5f;
    [Min(0.05f)][SerializeField] private float minRepickTime = 0.6f;

    [Header("Orientación del modelo hacia el jugador")]  
    [SerializeField] private bool tiltTowardsPlayer = true;
    [Range(0f, 89f)][SerializeField] private float maxPitchAngle = 60f;
    [Min(0.1f)][SerializeField] private float pitchSpeed = 8f;
    [Min(0.1f)][SerializeField] private float pitchMinFlatDistance = 1f;
    [Range(0f, 45f)][SerializeField] private float maxBankAngle = 0f;
    [Min(0.1f)][SerializeField] private float bankSpeed = 6f;

    [Header("Distancias (horizontales)")]
    [Min(1f)][SerializeField] private float attackRange = 16f;   
    [Min(1f)][SerializeField] private float preferredDistance = 10f;
    [Min(0.5f)][SerializeField] private float minDistance = 6f; 
    [SerializeField] private Vector2 edgeApproach = new Vector2(1f, 2f);    
    [SerializeField] private Vector2 repositionInterval = new Vector2(1.5f, 3f); 
    [SerializeField] private Vector2 repositionAngle = new Vector2(25f, 70f);
    [Min(0f)][SerializeField] private float distanceJitter = 1.5f;
    [Min(0.05f)][SerializeField] private float repathInterval = 0.25f;
    [Min(0.5f)][SerializeField] private float navMeshSampleRadius = 3f;

    [Header("Ataque")]  
    [Min(0f)][SerializeField] private int projectileDamage = 6;
    [Min(1f)][SerializeField] private int projectileSpeed = 14;   
    [Min(0.2f)][SerializeField] private float fireInterval = 2.5f;  
    [Min(0f)][SerializeField] private float fireIntervalVariance = 0.5f;  
    [Min(0f)][SerializeField] private float firstShotDelay = 1.2f;
    [SerializeField] private float aimHeightOffset = 1f;   
    [SerializeField] private LayerMask lineOfSightMask = ~0;

    [Header("Anticipacion del disparo")]
    [Min(0f)][SerializeField] private float windupTime = 0.45f; 
    [Range(0f, 1f)][SerializeField] private float windupSpeedMultiplier = 0.3f;
    [SerializeField] private Color telegraphColor = new Color(1f, 0.85f, 0.3f, 1f);
    [SerializeField] private GameObject telegraphObject;
    [Min(0f)][SerializeField] private float telegraphScalePunch = 0.15f;

    [Header("Reacción al daño")]
    [Min(0f)][SerializeField] private float knockbackForce = 5f;
    [Min(0f)][SerializeField] private float knockbackDuration = 0.12f;
    [Min(0f)][SerializeField] private float knockbackLift = 0.6f;

    [Header("Audio")]
    [SerializeField] private AudioClip shootSound;
    [Range(0f, 1f)][SerializeField] private float shootVolume = 1f;
    [Range(-1f, 0.5f)][SerializeField] private float shootPitchVariance = -1f; 
    [SerializeField] private AudioClip[] deathSounds;    
    [Range(0f, 1f)][SerializeField] private float deathVolume = 1f;
    [Range(-1f, 0.5f)][SerializeField] private float deathPitchVariance = -1f;



    public event System.Action<FlyingEnemyAI> OnDied;
    public float ProjectileDamage => projectileDamage;
    public bool IsWindingUp => isWindingUp;

    private static readonly RaycastHit[] rayBuffer = new RaycastHit[8];

    private PlayerScore playerScore;
    private NavMeshAgent agent;
    private EnemyHitFeedback feedback;
    private int baseLife;
    private int baseProjectileDamage;
    private int maxLife;
    private PlayerHealth playerHealth;

    private MoveMode mode = MoveMode.Approach;
    private bool hasMode;

    private float currentHeight;
    private float targetHeight;
    private float heightVelocity;
    private float heightTimer;
    private float liftOffset;
    private float bobPhase;
    private float ceilingLimit;
    private float ceilingTimer;

    private float repathTimer;
    private float repositionTimer;
    private float attackTimer;
    private float currentFireRange;

    private bool isWindingUp;
    private bool isKnockedBack;
    private bool isDying;
    private bool warnedNoProjectile;
    private float knockbackTimer;
    private Vector3 knockbackDirection;
    private Coroutine attackRoutine;
    private Vector3 visualBaseScale = Vector3.one;

    private NavMeshQueryFilter queryFilter;
    private float smoothedGroundY;
    private float groundYVelocity;
    private bool groundYInitialized;
    private float lastPickTime = -999f;
    private float currentPitch;
    private float currentBank;
    private bool warnedNoVisual;

    private Vector3 MuzzlePosition => muzzle != null ? muzzle.position : transform.position;
    private Vector3 AimPoint => player.position + Vector3.up * aimHeightOffset;

    // ---------- Ciclo de vida ----------
    private void Start()
    {
        maxLife = life;

        if (player != null)
            playerHealth = player.GetComponentInChildren<PlayerHealth>();
    }
    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        feedback = GetComponent<EnemyHitFeedback>();

        baseLife = life;
        baseProjectileDamage = projectileDamage;

        agent.updateRotation = false;
        agent.speed = flySpeed;
        agent.acceleration = acceleration;
        agent.autoBraking = true;
        agent.stoppingDistance = 0.3f;
        agent.avoidancePriority = Random.Range(80, 100); 
        if (!useObstacleAvoidance)
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;

        queryFilter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

        if (forceKinematicRigidbody)
        {
            Rigidbody body = GetComponent<Rigidbody>();
            if (body != null)
            {
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.None;
            }
        }

        currentHeight = targetHeight = Random.Range(minHeight, maxHeight);
        agent.baseOffset = currentHeight;
        ceilingLimit = maxHeight;
        heightTimer = RandomRange(heightChangeInterval);
        bobPhase = Random.Range(0f, Mathf.PI * 2f);

        attackTimer = firstShotDelay;
        PickFireRange();

        if (visualRoot != null) visualBaseScale = visualRoot.localScale;
        if (telegraphObject != null) telegraphObject.SetActive(false);

        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                player = playerObj.transform;
                playerScore = player.GetComponent<PlayerScore>();
                if (playerScore == null)
                    Debug.LogWarning($"{name}: no encontré un componente PlayerScore en '{player.name}'. No se va a contar el score.");
            }                
            else
                Debug.LogWarning($"{name}: no encontré ningún objeto con tag 'Player'.");     
        }
    }

    private void Update()
    {
        if (isDying) return;

        float dt = Time.deltaTime;
        UpdateAltitude(dt);

        if (player == null) return;

        FacePlayer(dt);
        UpdateVisualTilt(dt);

        if (isKnockedBack)
        {
            UpdateKnockback(dt);
            return;
        }

        if (!agent.isOnNavMesh) return;

        float distance = FlatDistanceToPlayer();
        UpdateMovement(distance, dt);
        UpdateAttack(distance, dt);
    }

    private void OnValidate()
    {
        if (maxHeight < minHeight) maxHeight = minHeight;
        if (edgeApproach.x < 0f) edgeApproach.x = 0f;
        if (edgeApproach.y < edgeApproach.x) edgeApproach.y = edgeApproach.x;

        float maxPreferred = attackRange - edgeApproach.y - 0.5f;
        if (preferredDistance > maxPreferred) preferredDistance = Mathf.Max(1f, maxPreferred);
        if (minDistance > preferredDistance - 0.5f) minDistance = Mathf.Max(0.5f, preferredDistance - 0.5f);
    }

    // ---------- IEnemyStats ----------
    public void InitializeEnemy(int health, int damage)
    {
        life = health;
        projectileDamage = damage;
    }

    public void ApplyScaling(int healthMultiplier, int healthBonus, int damageMultiplier, int damageBonus)
    {
        life = baseLife * healthMultiplier + healthBonus;
        projectileDamage = baseProjectileDamage * damageMultiplier + damageBonus;
    }

    // ---------- Altura ----------

    private void UpdateAltitude(float dt)
    {
        if (!agent.enabled) return;

        heightTimer -= dt;
        if (heightTimer <= 0f)
        {
            targetHeight = Random.Range(minHeight, maxHeight);
            heightTimer = RandomRange(heightChangeInterval);
        }

        ceilingTimer -= dt;
        if (ceilingTimer <= 0f)
        {
            ceilingTimer = 0.2f;
            ceilingLimit = ComputeCeilingLimit();
        }

        float target = Mathf.Max(0.5f, Mathf.Min(targetHeight, ceilingLimit));
        currentHeight = Mathf.SmoothDamp(currentHeight, target, ref heightVelocity, heightSmoothTime, Mathf.Infinity, dt);

        liftOffset = Mathf.Lerp(liftOffset, 0f, 1f - Mathf.Exp(-6f * dt));
        bobPhase += dt * bobFrequency * Mathf.PI * 2f;

        float offset = currentHeight + liftOffset + Mathf.Sin(bobPhase) * bobAmplitude;
        if (ceilingMask.value != 0) offset = Mathf.Min(offset, ceilingLimit);

        if (groundHeightSmoothTime > 0f && agent.isOnNavMesh)
        {
            float rawGroundY = transform.position.y - agent.baseOffset; 
            if (!groundYInitialized)
            {
                smoothedGroundY = rawGroundY;
                groundYVelocity = 0f;
                groundYInitialized = true;
            }

            smoothedGroundY = Mathf.SmoothDamp(smoothedGroundY, rawGroundY, ref groundYVelocity, groundHeightSmoothTime, Mathf.Infinity, dt);
            offset += smoothedGroundY - rawGroundY;
        }

        agent.baseOffset = Mathf.Max(0.3f, offset);
    }

    private float ComputeCeilingLimit()
    {
        if (ceilingMask.value == 0) return maxHeight;

        Vector3 groundPos = transform.position - Vector3.up * agent.baseOffset;
        float checkDistance = maxHeight + ceilingClearance + 1f;

        if (FirstBlockingHit(groundPos + Vector3.up * 0.1f, Vector3.up, checkDistance, ceilingMask, out float hitDistance))
            return Mathf.Max(0.5f, hitDistance + 0.1f - ceilingClearance);

        return maxHeight;
    }

    // ---------- Movimiento ----------

    private void UpdateMovement(float distance, float dt)
    {
        repathTimer -= dt;
        repositionTimer -= dt;

        MoveMode desired;
        if (distance > currentFireRange) desired = MoveMode.Approach;
        else if (distance < minDistance) desired = MoveMode.Retreat;
        else desired = MoveMode.Reposition;

        bool changed = !hasMode || desired != mode;
        mode = desired;
        hasMode = true;

        if (mode == MoveMode.Reposition)
        {
            bool arrived = ReachedDestination() && Time.time - lastPickTime >= minRepickTime; // tes
            if (changed || repositionTimer <= 0f || arrived)
            {
                PickRepositionPoint();
                lastPickTime = Time.time;
                repositionTimer = RandomRange(repositionInterval);
            }
            return;
        }

        if (!changed && repathTimer > 0f) return;
        repathTimer = repathInterval;

        Vector3 dirFromPlayer = FlatDirectionFromPlayer();
        float wantedDistance = mode == MoveMode.Approach
            ? Mathf.Min(preferredDistance, currentFireRange - 0.5f)
            : preferredDistance;

        bool ok = TrySetDestination(player.position + dirFromPlayer * wantedDistance);
        if (!ok && mode == MoveMode.Approach)
            agent.SetDestination(player.position);
    }

    private void PickRepositionPoint()
    {
        Vector3 baseDir = FlatDirectionFromPlayer();

        float minD = minDistance + 0.5f;
        float maxD = Mathf.Max(minD, currentFireRange - 0.5f);
        float wantedDistance = Mathf.Clamp(preferredDistance + Random.Range(-distanceJitter, distanceJitter), minD, maxD);

        float angle = RandomRange(repositionAngle);
        float sign = Random.value < 0.5f ? -1f : 1f;

        for (int i = 0; i < 2; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, angle * sign, 0f) * baseDir;
            if (TrySetDestination(player.position + dir * wantedDistance))
                return;
            sign = -sign;
        }
    }

    private bool TrySetDestination(Vector3 point)
    {       
        if (NavMesh.SamplePosition(point, out NavMeshHit hit, navMeshSampleRadius, queryFilter))
        {           
            Vector3 flat = hit.position - agent.nextPosition;
            flat.y = 0f;
            if (flat.sqrMagnitude < minDestinationDistance * minDestinationDistance)
                return false;

            agent.SetDestination(hit.position);
            return true;
        }
        return false;
    }

    private bool ReachedDestination()
    {
        return !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.25f;
    }

    private void FacePlayer(float dt)
    {
        Vector3 look = player.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.001f) return;

        Quaternion target = Quaternion.LookRotation(look);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-turnSpeed * dt));
    }

    private void UpdateVisualTilt(float dt)
    {
        if (!tiltTowardsPlayer || player == null) return;

        if (visualRoot == null)
        {
            if (!warnedNoVisual)
            {
                warnedNoVisual = true;
                Debug.LogWarning($"{name}: no hay 'Visual Root' asignado, el modelo no se inclinará hacia el jugador.");
            }
            return;
        }

        Vector3 toPlayer = AimPoint - visualRoot.position;
        float flat = Mathf.Max(pitchMinFlatDistance, new Vector2(toPlayer.x, toPlayer.z).magnitude);

        float targetPitch = Mathf.Clamp(-Mathf.Atan2(toPlayer.y, flat) * Mathf.Rad2Deg, -maxPitchAngle, maxPitchAngle);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, 1f - Mathf.Exp(-pitchSpeed * dt));

        float targetBank = 0f;
        if (maxBankAngle > 0f && agent.isOnNavMesh)
        {
            float lateral = Vector3.Dot(agent.velocity, transform.right);
            targetBank = Mathf.Clamp(-lateral / Mathf.Max(0.1f, flySpeed), -1f, 1f) * maxBankAngle; // se ladea hacia donde se desplaza
        }
        currentBank = Mathf.Lerp(currentBank, targetBank, 1f - Mathf.Exp(-bankSpeed * dt));

        visualRoot.localRotation = Quaternion.Euler(currentPitch, 0f, currentBank);
    }

    private float FlatDistanceToPlayer()
    {
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    private Vector3 FlatDirectionFromPlayer()
    {
        Vector3 d = transform.position - player.position;
        d.y = 0f;

        if (d.sqrMagnitude < 0.001f)
        {
            Vector2 r = Random.insideUnitCircle;
            d = r.sqrMagnitude > 0.0001f ? new Vector3(r.x, 0f, r.y) : Vector3.forward;
        }

        return d.normalized;
    }

    // ---------- Ataque ----------

    private void UpdateAttack(float distance, float dt)
    {
        if (isWindingUp) return;

        attackTimer -= dt;
        if (attackTimer > 0f) return;
        if (distance > currentFireRange) return;

        if (!HasLineOfSight())
        {    
            if (mode == MoveMode.Reposition) repositionTimer = 0f;
            attackTimer = 0.25f;
            return;
        }

        attackRoutine = StartCoroutine(AttackRoutine());
    }

    private IEnumerator AttackRoutine()
    {
        isWindingUp = true;

        agent.speed = flySpeed * windupSpeedMultiplier;
        feedback.SetTint(telegraphColor);
        if (telegraphObject != null) telegraphObject.SetActive(true);

        float t = 0f;
        while (t < windupTime)
        {
            t += Time.deltaTime;
            if (visualRoot != null)
            {
                float progress = Mathf.Clamp01(t / Mathf.Max(0.01f, windupTime));
                visualRoot.localScale = visualBaseScale * (1f + telegraphScalePunch * Mathf.Sin(progress * Mathf.PI));
            }
            yield return null;
        }

        EndTelegraph();

        if (!isDying && player != null && HasLineOfSight())
        {
            Fire();
            attackTimer = Mathf.Max(0.2f, fireInterval + Random.Range(-fireIntervalVariance, fireIntervalVariance));
            PickFireRange();
        }
        else
        {
            attackTimer = 0.5f;
        }

        isWindingUp = false;
        attackRoutine = null;
    }

    private void EndTelegraph()
    {
        if (agent != null && agent.enabled) agent.speed = flySpeed;
        if (feedback != null) feedback.ClearTint();
        if (telegraphObject != null) telegraphObject.SetActive(false);
        if (visualRoot != null) visualRoot.localScale = visualBaseScale;
    }
    private void Fire()
    {
        if (projectilePrefab == null)
        {
            if (!warnedNoProjectile)
            {
                warnedNoProjectile = true;       
            }
            return;
        }

        Vector3 origin = MuzzlePosition;
        Vector3 direction = AimPoint - origin;
        if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;

        EnemyProjectile projectile = Instantiate(projectilePrefab, origin, Quaternion.LookRotation(direction));
        projectile.Initialize(projectileDamage, projectileSpeed, attackRange * 1.5f);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySound3D(SoundCategory.SFX, shootSound, origin, shootVolume, shootPitchVariance, projectile.transform);
        }

    }


    private void PickFireRange()
    {
        currentFireRange = Mathf.Max(minDistance + 0.5f, attackRange - RandomRange(edgeApproach));
    }

    private bool HasLineOfSight()
    {
        if (player == null) return false;

        Vector3 from = MuzzlePosition;
        Vector3 delta = AimPoint - from;
        float distance = delta.magnitude;
        if (distance < 0.01f) return true;

        return !FirstBlockingHit(from, delta / distance, distance, lineOfSightMask, out _);
    }

    private bool FirstBlockingHit(Vector3 origin, Vector3 direction, float maxDistance, LayerMask mask, out float hitDistance)
    {
        hitDistance = float.MaxValue;
        bool found = false;

        int count = Physics.RaycastNonAlloc(origin, direction, rayBuffer, maxDistance, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider col = rayBuffer[i].collider;
            if (col == null) continue;
            if (player != null && col.transform.IsChildOf(player)) continue;
            if (EnemyProjectile.IsEnemyCollider(col)) continue;

            if (rayBuffer[i].distance < hitDistance)
            {
                hitDistance = rayBuffer[i].distance;
                found = true;
            }
        }

        return found;
    }

    // ---------- Daño

    public void TakeDamage(int damage)
    {
        TakeDamage(damage, feedback.DefaultDamagePoint, false);
    }

    public void TakeDamage(int damage, Vector3 hitPoint, bool isHeadshot)
    {
        if (isDying) return;

        feedback.PlayHitFlash();

        if (isHeadshot)
            damage = life;

        life -= damage;
        feedback.SpawnDamageNumber(damage, hitPoint, isHeadshot);

        if (life <= 0f)
        {
            Die();
            return;
        }

        ApplyKnockback(hitPoint);
    }

    private void ApplyKnockback(Vector3 hitPoint)
    {
        liftOffset = Mathf.Min(liftOffset + knockbackLift, knockbackLift * 2f);

        if (knockbackDuration <= 0f || knockbackForce <= 0f) return;

        Vector3 dir = transform.position - (player != null ? player.position : hitPoint);
        dir.y = 0f;
        knockbackDirection = dir.sqrMagnitude > 0.001f ? dir.normalized : -transform.forward;
        knockbackTimer = knockbackDuration;
        isKnockedBack = true;

        if (agent.isOnNavMesh) agent.isStopped = true;
    }

    private void UpdateKnockback(float dt)
    {
        knockbackTimer -= dt;

        if (agent.isOnNavMesh)
            agent.Move(knockbackDirection * knockbackForce * dt);

        if (knockbackTimer <= 0f)
        {
            isKnockedBack = false;
            if (agent.isOnNavMesh) agent.isStopped = false;
        }
    }

    private void Die()
    {
        isDying = true;

        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
        }
        EndTelegraph();

        OnDied?.Invoke(this);

        Vector3 groundPos = transform.position - Vector3.up * (agent.enabled ? agent.baseOffset : 0f);

        if (agent.isOnNavMesh) agent.isStopped = true;
        agent.enabled = false;

        if (xpPoint != null)
            Instantiate(xpPoint, groundPos, Quaternion.identity);

        if (coinPoint != null && Random.Range(0, 3) == 0)
        {
            Instantiate(coinPoint, transform.position, transform.rotation);
        }

        if (playerScore != null)
            playerScore.EnemyKilled();

        if (playerHealth != null)
            playerHealth.ApplyLifeSteal(maxLife);

        // Sonido de muerte aleatorio, en la posición actual del slime
        if (SoundManager.Instance != null && deathSounds != null && deathSounds.Length > 0)
        {
            AudioClip clip = deathSounds[Random.Range(0, deathSounds.Length)];
            SoundManager.Instance.PlaySound3D(SoundCategory.SFX, clip, transform.position, deathVolume, deathPitchVariance);
        }

        Destroy(gameObject);
    }


    // ---------- Utilidades ----------

    private static float RandomRange(Vector2 range)
    {
        return Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, preferredDistance);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, minDistance);
    }
}
