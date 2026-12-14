using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

// kinematic chaser without navmesh: sweeps its boxcollider, climbs walls and applies its own gravity
[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(Rigidbody))]
public class EnemyAI : MonoBehaviour, IDamageable, IEnemyStats, IHitReceiver
{
    #region Inspector

    [Header("Referencias")]
    [SerializeField] private Transform player; // optional, found by tag if empty

    public int life;

    [Header("Daño por contacto")]
    [SerializeField] private int attackDamage = 10;
    [SerializeField] private float damageDelay = 1f; // seconds between hits

    [Header("Contacto")]
    [SerializeField] private float contactMemory = 0.1f; // must exceed the fixed timestep
    [SerializeField] private bool useOverlapContactCheck = true;
    [Min(0f)][SerializeField] private float contactMargin = 0.15f;
    [Min(0.5f)][SerializeField] private float contactCheckDistance = 4f;

    [Header("Movimiento")]
    [Min(0f)][SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private bool lookAtPlayerWhileChasing = true;
    [Min(0.1f)][SerializeField] private float lookTurnSpeed = 10f;
    [Min(0f)][SerializeField] private float gravity = 30f;
    [Min(1f)][SerializeField] private float maxFallSpeed = 40f;

    [Header("Terreno y paredes")]
    [FormerlySerializedAs("groundMask")]
    [SerializeField] private LayerMask obstacleMask; // floor and walls, must not include the enemy layer
    [Range(1f, 89f)][SerializeField] private float maxWalkableAngle = 50f; // steeper surfaces are walls
    [Min(0f)][SerializeField] private float stepHeight = 0.3f;
    [Min(0f)][SerializeField] private float groundSnapDistance = 0.4f;
    [Min(0.001f)][SerializeField] private float skinWidth = 0.02f;

    [Header("Escalada")]
    [Min(0f)][SerializeField] private float climbSpeed = 5f;

    [Header("Separación entre enemigos")]
    [SerializeField] private bool useSeparation = true;
    [Min(0f)][SerializeField] private float separationRadius = 0f; // 0 = box width
    [Min(0f)][SerializeField] private float separationStrength = 0.5f; // fraction of move speed

    [Header("Seguridad")]
    [Min(0f)][SerializeField] private float despawnBelowPlayerY = 100f; // 0 = disabled

    [Header("Adaptación al terreno (modelo)")]
    [SerializeField] private Transform visualPivot; // child at the feet holding the model
    [SerializeField] private bool alignToGround = true;
    [Range(0f, 80f)][SerializeField] private float maxTiltAngle = 40f;
    [Min(0.1f)][SerializeField] private float tiltSmoothness = 12f;
    [Min(0.01f)][SerializeField] private float groundProbeInterval = 0.05f;
    [Min(0.1f)][SerializeField] private float surfaceProbeDistance = 1.5f;
    [SerializeField] private bool snapModelToSlope = true;
    [Min(0f)][SerializeField] private float maxModelDrop = 0.6f;

    [Header("Knockback")]
    [SerializeField] private float knockbackForce = 6f;
    [SerializeField] private float knockbackDuration = 0.15f;

    [Header("Numero de daño")]
    [SerializeField] private DamageNumber damageNumberPrefab;
    [SerializeField] private Transform damageNumberSpawnPoint;

    [Header("Experiencia al morir")]
    [SerializeField] private GameObject xpPoint;
    [SerializeField] private GameObject coinPoint;

    [Header("Hit Flash")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.5f, 0.5f, 1f);
    [SerializeField] private float hitFlashDuration = 0.1f;

    [Header("Muerte")]
    [SerializeField] private float deathDelay = 0.05f;
    [SerializeField] private AudioClip[] deathSounds;

    [Header("Debug")]
    [SerializeField] private bool debugGizmos = false; // green walk, orange climb, cyan air

    #endregion

    #region State

    private const float MinChaseDistance = 0.05f;
    private const int MaxDepenetrationIterations = 4;

    private Renderer[] enemyRenderers;
    private Material[][] originalMaterials;
    private Color[][] originalColors;
    private string[][] colorProperties;
    private Coroutine hitFlashCoroutine;

    private Rigidbody rb;
    private BoxCollider bodyBox;
    private PlayerHealth playerHealth;
    private PlayerScore playerScore;

    private float nextDamageTime;
    private float lastHitTime = -999f;
    private float lastContactTime = -999f;

    private bool isKnockedBack;
    private float knockbackTimer;
    private Vector3 knockbackDirection;

    private bool isDying;

    private int playerLayerMask;
    private readonly Collider[] contactBuffer = new Collider[16];
    private readonly Collider[] overlapBuffer = new Collider[16];

    private int castMask; // obstacle mask without enemy and player layers
    private float cosMaxWalk;
    private Quaternion yaw = Quaternion.identity;
    private float verticalVelocity;
    private bool grounded;
    private Vector3 groundNormal = Vector3.up;
    private bool climbing;
    private Vector3 lastWallNormal = Vector3.forward;

    private static readonly List<EnemyAI> activeEnemies = new List<EnemyAI>();
    private Vector3 separationVelocity;
    private int separationCountdown;

    private Vector3 smoothedNormal = Vector3.up;
    private Vector3 targetNormal = Vector3.up;
    private Quaternion lastYaw = Quaternion.identity;
    private float probeTimer;
    private bool alignmentInitialized;
    private float targetDrop;
    private float smoothedDrop;
    private Vector3 pivotBaseLocalPos;
    private bool pivotBaseCached;

    private bool restoreInterpolation;

    private int baseLife;
    private int baseAttackDamage;
    private int maxLife;

    #endregion

    #region Public API

    public Vector3 DesiredMoveDirection { get; private set; }
    public bool IsAttacking => Time.time - lastHitTime < 0.3f;
    public float AttackDamage => attackDamage;

    // raised once, used by the spawner to track alive enemies
    public event System.Action<EnemyAI> OnDied;

    public void InitializeEnemy(int health, int damage)
    {
        life = health;
        attackDamage = damage;
    }

    public void ApplyScaling(int healthMultiplier, int healthBonus, int damageMultiplier, int damageBonus)
    {
        life = baseLife * healthMultiplier + healthBonus;
        attackDamage = baseAttackDamage * damageMultiplier + damageBonus;
    }

    public void Teleport(Vector3 position)
    {
        rb.interpolation = RigidbodyInterpolation.None;
        restoreInterpolation = true;

        transform.position = position;
        rb.position = position;
        Physics.SyncTransforms(); 

        verticalVelocity = 0f;
        grounded = false;
        climbing = false;
    }

    // places the bottom of the collider on the given ground point
    public void PlaceFeetAt(Vector3 feetPoint)
    {
        Vector3 s = transform.lossyScale;
        float bottom = transform.TransformPoint(bodyBox.center).y - Mathf.Abs(bodyBox.size.y * s.y) * 0.5f;

        Vector3 p = transform.position;
        p.x = feetPoint.x;
        p.z = feetPoint.z;
        p.y += feetPoint.y + skinWidth - bottom;
        Teleport(p);
    }

    #endregion

    #region Unity

    private void Awake()
    {
        bodyBox = GetComponent<BoxCollider>();

        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // a leftover navmeshagent would fight this movement
        NavMeshAgent legacyAgent = GetComponent<NavMeshAgent>();
        if (legacyAgent != null)
        {
            legacyAgent.enabled = false;
            Destroy(legacyAgent);
        }

        baseLife = life;
        baseAttackDamage = attackDamage;

        cosMaxWalk = Mathf.Cos(maxWalkableAngle * Mathf.Deg2Rad);

        Vector3 fwd = transform.forward;
        fwd.y = 0f;
        yaw = fwd.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : Quaternion.identity;
        lastYaw = yaw;

        if (obstacleMask.value == 0)
        {
            obstacleMask = LayerMask.GetMask("Ground");
            if (obstacleMask.value == 0)
                Debug.LogWarning($"{name}: no hay Obstacle Mask ni capa 'Ground', el enemigo no detectará suelo ni paredes.");
        }

        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                player = playerObj.transform;
        }

        if (player != null)
        {
            playerHealth = player.GetComponentInChildren<PlayerHealth>();
            playerScore = player.GetComponent<PlayerScore>();
        }

        CachePlayerLayers();

        int ownLayerBit = 1 << gameObject.layer;
        if ((obstacleMask.value & ownLayerBit) != 0)
            Debug.LogWarning($"{name}: la capa del enemigo está en Obstacle Mask, las paredes en esa capa se ignoran.");

        castMask = obstacleMask.value & ~ownLayerBit & ~playerLayerMask;

        probeTimer = Random.Range(0f, groundProbeInterval);
        separationCountdown = Random.Range(1, 4);

        CacheHitFlashMaterials();
    }

    private void OnEnable()
    {
        activeEnemies.Add(this);
    }

    private void OnDisable()
    {
        activeEnemies.Remove(this);
    }

    private void Start()
    {
        maxLife = life; // includes spawner scaling

        // the spawner may have moved the transform after instantiate
        rb.position = transform.position;
        rb.rotation = yaw;

        UpdateGroundAlignment(0f, true);
    }

    private void FixedUpdate()
    {
        if (isDying || player == null) return;

        float dt = Time.fixedDeltaTime;

        CheckOverlapContact();

        if (DespawnIfOutOfWorld()) return;

        Vector3 velocity = Vector3.zero;
        Vector3 chaseDir = Vector3.zero; // decides whether to climb
        bool allowClimb = true;

        if (isKnockedBack)
        {
            knockbackTimer -= dt;
            velocity = knockbackDirection * knockbackForce;
            allowClimb = false;

            if (knockbackTimer <= 0f)
                isKnockedBack = false;
        }
        else if (Time.time - lastContactTime < contactMemory)
        {
            // hold position while touching the player
            FaceDirection(player.position - rb.position, 8f, dt);
        }
        else
        {
            Vector3 toPlayer = player.position - rb.position;
            toPlayer.y = 0f;

            if (toPlayer.sqrMagnitude > MinChaseDistance * MinChaseDistance)
            {
                chaseDir = toPlayer.normalized;
                velocity = chaseDir * moveSpeed;

                if (useSeparation)
                    velocity += GetSeparationVelocity();

                FaceDirection(lookAtPlayerWhileChasing ? chaseDir : velocity, lookTurnSpeed, dt);
            }
        }

        DesiredMoveDirection = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector3.zero;

        MoveBody(velocity, chaseDir, allowClimb, dt);
        rb.MoveRotation(yaw);
    }

    private void LateUpdate()
    {
        if (isDying) return;

        UpdateGroundAlignment(Time.deltaTime, false); // visual only
    }

    #endregion

    #region Movement

    private void GetBodyBox(out Vector3 centerOffset, out Vector3 half)
    {
        Vector3 s = transform.lossyScale;
        centerOffset = yaw * Vector3.Scale(bodyBox.center, s);
        half = new Vector3(
            Mathf.Abs(bodyBox.size.x * s.x),
            Mathf.Abs(bodyBox.size.y * s.y),
            Mathf.Abs(bodyBox.size.z * s.z)) * 0.5f;
    }

    private bool IsWalkable(Vector3 normal)
    {
        return normal.y >= cosMaxWalk;
    }

    private bool CastBox(Vector3 center, Vector3 half, Vector3 dir, float distance, out RaycastHit hit)
    {
        // casts skip colliders overlapping at the start, so cast a shrunk box and correct the distance
        float inset = skinWidth * 0.5f;
        Vector3 castHalf = Vector3.Max(half - Vector3.one * inset, Vector3.one * inset);

        if (!Physics.BoxCast(center, castHalf, dir, out hit, yaw, distance + inset, castMask, QueryTriggerInteraction.Ignore))
            return false;

        hit.distance = Mathf.Max(0f, hit.distance - inset);
        return true;
    }

    private void Depenetrate(ref Vector3 pos, Vector3 centerOffset, Vector3 half)
    {
        for (int iteration = 0; iteration < MaxDepenetrationIterations; iteration++)
        {
            int count = Physics.OverlapBoxNonAlloc(pos + centerOffset, half, overlapBuffer, yaw, castMask, QueryTriggerInteraction.Ignore);
            bool moved = false;

            for (int i = 0; i < count; i++)
            {
                Collider other = overlapBuffer[i];
                if (other.transform.IsChildOf(transform)) continue;

                Transform t = other.transform;
                if (!Physics.ComputePenetration(bodyBox, pos, yaw, other, t.position, t.rotation, out Vector3 direction, out float distance))
                    continue;

                pos += direction * (distance + skinWidth);
                moved = true;
            }

            if (!moved) return;
        }
    }

    private void FaceDirection(Vector3 dirXZ, float turnSpeed, float dt)
    {
        dirXZ.y = 0f;
        if (dirXZ.sqrMagnitude < 0.001f) return;

        Quaternion target = Quaternion.LookRotation(dirXZ.normalized, Vector3.up);
        yaw = Quaternion.Slerp(yaw, target, 1f - Mathf.Exp(-turnSpeed * dt));
    }

    private void MoveBody(Vector3 velocity, Vector3 climbDir, bool allowClimb, float dt)
    {
        Vector3 pos = rb.position;
        GetBodyBox(out Vector3 centerOffset, out Vector3 half);

        // rotation is not swept, so clear any overlap before casting
        Depenetrate(ref pos, centerOffset, half);

        // raised box that ignores obstacles lower than a step
        float lift = Mathf.Min(stepHeight, half.y);
        Vector3 stepHalf = new Vector3(half.x, Mathf.Max(0.02f, half.y - lift * 0.5f), half.z);
        Vector3 stepOffset = centerOffset + Vector3.up * (lift * 0.5f);

        bool climbNow = false;
        Vector3 wallNormal = Vector3.zero;

        // horizontal
        Vector3 move = velocity * dt;
        if (move.sqrMagnitude > 1e-8f)
        {
            // follow the ground plane on ramps
            if (grounded && groundNormal.y > 0.05f)
                move.y = -(groundNormal.x * move.x + groundNormal.z * move.z) / groundNormal.y;

            for (int i = 0; i < 3; i++)
            {
                float dist = move.magnitude;
                if (dist < 1e-4f) break;
                Vector3 dir = move / dist;

                if (!CastBox(pos + stepOffset, stepHalf, dir, dist + skinWidth, out RaycastHit hit))
                {
                    pos += move;
                    break;
                }

                float adv = Mathf.Clamp(hit.distance - skinWidth, 0f, dist);
                pos += dir * adv;
                Vector3 remaining = dir * (dist - adv);

                // facing a wall: climb it
                if (allowClimb && !IsWalkable(hit.normal) && Vector3.Dot(hit.normal, climbDir) < -0.1f)
                {
                    climbNow = true;
                    wallNormal = hit.normal;
                    break;
                }

                // otherwise slide along the surface
                move = Vector3.ProjectOnPlane(remaining, hit.normal);
            }
        }

        if (climbNow)
        {
            climbing = true;
            grounded = false;
            verticalVelocity = 0f;
            lastWallNormal = wallNormal;

            float up = climbSpeed * dt;
            if (CastBox(pos + centerOffset, half, Vector3.up, up + skinWidth, out RaycastHit ceiling))
                up = Mathf.Clamp(ceiling.distance - skinWidth, 0f, up);
            pos.y += up;

            // blocked above: slide sideways looking for an edge
            if (up < climbSpeed * dt * 0.25f)
            {
                Vector3 side = Vector3.ProjectOnPlane(climbDir, wallNormal);
                side.y = 0f;
                if (side.sqrMagnitude < 1e-4f)
                    side = Vector3.Cross(Vector3.up, wallNormal);

                if (side.sqrMagnitude > 1e-4f)
                {
                    side = side.normalized;
                    float sideDist = moveSpeed * dt;
                    if (CastBox(pos + stepOffset, stepHalf, side, sideDist + skinWidth, out RaycastHit sideHit))
                        sideDist = Mathf.Clamp(sideHit.distance - skinWidth, 0f, sideDist);
                    pos += side * sideDist;
                }
            }
        }
        else
        {
            climbing = false;
            ResolveVertical(ref pos, centerOffset, half, lift, dt);
        }

        rb.MovePosition(pos);
    }

    private void ResolveVertical(ref Vector3 pos, Vector3 centerOffset, Vector3 half, float lift, float dt)
    {
        bool wasGrounded = grounded;
        float fall;

        if (wasGrounded)
        {
            verticalVelocity = 0f;
            fall = groundSnapDistance;
        }
        else
        {
            verticalVelocity = Mathf.Max(verticalVelocity - gravity * dt, -maxFallSpeed);
            fall = -verticalVelocity * dt;
        }

        // cast down from above to handle steps and ramps, limited by the free headroom
        float raise = lift;
        if (CastBox(pos + centerOffset, half, Vector3.up, lift + skinWidth, out RaycastHit ceiling))
            raise = Mathf.Clamp(ceiling.distance - skinWidth, 0f, lift);

        Vector3 start = pos + Vector3.up * raise;
        if (CastBox(start + centerOffset, half, Vector3.down, raise + fall + skinWidth, out RaycastHit hit))
        {
            pos.y = start.y - hit.distance + skinWidth;
            verticalVelocity = 0f;
            grounded = IsWalkable(hit.normal);
            if (grounded) groundNormal = hit.normal;
            return;
        }

        if (!wasGrounded)
            pos.y -= fall;

        grounded = false;
    }

    private bool DespawnIfOutOfWorld()
    {
        if (despawnBelowPlayerY <= 0f) return false;
        if (rb.position.y > player.position.y - despawnBelowPlayerY) return false;

        isDying = true;
        OnDied?.Invoke(this); // no xp or score
        Destroy(gameObject);
        return true;
    }

    #endregion

    #region Separation

    private Vector3 GetSeparationVelocity()
    {
        // recalculated every few steps
        if (--separationCountdown > 0) return separationVelocity;
        separationCountdown = 3;

        GetBodyBox(out _, out Vector3 half);
        float radius = separationRadius > 0f ? separationRadius : Mathf.Max(half.x, half.z) * 2f;
        float radiusSqr = radius * radius;

        Vector3 myPos = rb.position;
        Vector3 push = Vector3.zero;

        for (int i = 0; i < activeEnemies.Count; i++)
        {
            EnemyAI other = activeEnemies[i];
            if (other == this || other.isDying || other.rb == null) continue;

            Vector3 away = myPos - other.rb.position;
            if (Mathf.Abs(away.y) > half.y * 2f) continue;
            away.y = 0f;

            float sqr = away.sqrMagnitude;
            if (sqr >= radiusSqr) continue;

            if (sqr < 0.0001f)
            {
                // same spot: fixed direction per instance
                float a = (GetInstanceID() & 1023) * 0.0061f;
                away = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                sqr = 1f;
            }

            float d = Mathf.Sqrt(sqr);
            push += away / d * (1f - d / radius);
        }

        separationVelocity = Vector3.ClampMagnitude(push, 1f) * (moveSpeed * separationStrength);
        return separationVelocity;
    }

    #endregion

    #region Ground Alignment

    private void UpdateGroundAlignment(float dt, bool snap)
    {
        Vector3 fwd = transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude > 0.0001f)
            lastYaw = Quaternion.LookRotation(fwd.normalized, Vector3.up);

        if (!alignToGround || visualPivot == null || visualPivot == transform) return;

        probeTimer -= dt;
        if (snap || !alignmentInitialized || probeTimer <= 0f)
        {
            probeTimer = groundProbeInterval * Random.Range(0.8f, 1.2f);
            ProbeSurface();
        }

        float k = (snap || !alignmentInitialized) ? 1f : 1f - Mathf.Exp(-tiltSmoothness * dt);
        alignmentInitialized = true;

        smoothedNormal = Vector3.Slerp(smoothedNormal, targetNormal, k);
        visualPivot.rotation = Quaternion.FromToRotation(Vector3.up, smoothedNormal) * lastYaw;

        if (!pivotBaseCached)
        {
            pivotBaseLocalPos = visualPivot.localPosition;
            pivotBaseCached = true;
        }

        smoothedDrop = Mathf.Lerp(smoothedDrop, snapModelToSlope ? targetDrop : 0f, k);
        visualPivot.localPosition = pivotBaseLocalPos + transform.InverseTransformVector(Vector3.down * smoothedDrop);
    }

    private void ProbeSurface()
    {
        if (castMask == 0)
        {
            targetNormal = Vector3.up;
            return;
        }

        GetBodyBox(out Vector3 centerOffset, out Vector3 half);
        Vector3 feet = transform.position + centerOffset - Vector3.up * half.y;
        Vector3 origin = feet + Vector3.up * 0.5f;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.5f + surfaceProbeDistance, castMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 n = hit.normal;
            float angle = Vector3.Angle(Vector3.up, n);
            if (angle > maxTiltAngle)
                n = Vector3.RotateTowards(Vector3.up, n, maxTiltAngle * Mathf.Deg2Rad, 0f);
            targetNormal = n.normalized;
            targetDrop = grounded ? Mathf.Clamp(feet.y - hit.point.y - skinWidth, 0f, maxModelDrop) : 0f;
        }
        else
        {
            targetNormal = Vector3.up;
            targetDrop = 0f;
        }
    }

    #endregion

    #region Contact Damage

    private void CachePlayerLayers()
    {
        playerLayerMask = 0;
        if (player == null) return;

        foreach (Collider c in player.GetComponentsInChildren<Collider>(true))
        {
            if (!c.isTrigger)
                playerLayerMask |= 1 << c.gameObject.layer;
        }
    }

    private void CheckOverlapContact()
    {
        if (!useOverlapContactCheck || playerLayerMask == 0) return;

        GetBodyBox(out Vector3 centerOffset, out Vector3 half);
        Vector3 center = rb.position + centerOffset;
        if ((player.position - center).sqrMagnitude > contactCheckDistance * contactCheckDistance) return;

        half += Vector3.one * contactMargin;

        int count = Physics.OverlapBoxNonAlloc(center, half, contactBuffer, yaw, playerLayerMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            TryDamagePlayer(contactBuffer[i]);
    }

    private void OnCollisionStay(Collision collision) => TryDamagePlayer(collision.collider);
    private void OnTriggerStay(Collider other) => TryDamagePlayer(other);

    private void TryDamagePlayer(Collider other)
    {
        if (isDying || player == null) return;
        if (other.transform != player && !other.transform.IsChildOf(player)) return;

        lastContactTime = Time.time;

        if (playerHealth == null || Time.time < nextDamageTime) return;

        playerHealth.TakeDamage(attackDamage);
        nextDamageTime = Time.time + damageDelay;
        lastHitTime = Time.time;
    }

    #endregion

    #region Damage and Death

    public void TakeDamage(int damage)
    {
        Vector3 fallbackPoint = damageNumberSpawnPoint != null
            ? damageNumberSpawnPoint.position
            : transform.position + Vector3.up * 1.5f;

        TakeDamage(damage, fallbackPoint);
    }

    public void TakeDamage(int damage, Vector3 hitPoint, bool isHeadshot = false)
    {
        Vector3 approxDir = transform.position - hitPoint;
        approxDir.y = 0f;
        approxDir = approxDir.sqrMagnitude > 0.001f ? approxDir.normalized : -transform.forward;

        TakeDamage(damage, hitPoint, approxDir, isHeadshot);
    }

    public void TakeDamage(int damage, Vector3 hitPoint, Vector3 hitDirection, bool isHeadshot = false)
    {
        if (isDying) return;

        PlayHitFlash();

        if (isHeadshot)
            damage = life;

        life -= damage;
        SpawnDamageNumber(damage, hitPoint, isHeadshot);

        if (life <= 0)
        {
            Die();
            return;
        }

        ApplyKnockback();
    }

    private void ApplyKnockback()
    {
        Vector3 dir = transform.position - (player != null ? player.position : transform.position - transform.forward);
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.001f ? dir.normalized : -transform.forward;

        knockbackDirection = dir;
        isKnockedBack = true;
        knockbackTimer = knockbackDuration;
    }

    private void Die()
    {
        isDying = true;
        DesiredMoveDirection = Vector3.zero;
        Vector3 deathPosition = transform.position;

        // notify first so the spawner count stays correct if something below fails
        OnDied?.Invoke(this);

        PlayDeathSound(deathPosition);

        // keep the flash color until destroyed
        if (hitFlashCoroutine != null)
        {
            StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = null;
        }
        SetHitFlashColor(hitFlashColor);

        if (xpPoint != null)
            Instantiate(xpPoint, deathPosition, transform.rotation);

        if (coinPoint != null && Random.Range(0, 3) == 0)
            Instantiate(coinPoint, deathPosition, transform.rotation);

        if (playerScore != null)
            playerScore.EnemyKilled();

        if (playerHealth != null)
            playerHealth.ApplyLifeSteal(maxLife);


        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;
        Destroy(gameObject, deathDelay);
    }

    private void PlayDeathSound(Vector3 position)
    {
        if (SoundManager.Instance == null || deathSounds == null) return;

        int validCount = 0;
        foreach (AudioClip clip in deathSounds)
        {
            if (clip != null) validCount++;
        }

        if (validCount == 0) return;

        int pick = Random.Range(0, validCount);
        foreach (AudioClip clip in deathSounds)
        {
            if (clip == null || pick-- > 0) continue;

            SoundManager.Instance.PlaySound3D(SoundCategory.SFX, clip, position);
            return;
        }
    }

    private void SpawnDamageNumber(float damage, Vector3 hitPoint, bool isHeadshot = false)
    {
        if (damageNumberPrefab == null) return;

        DamageNumber instance = Instantiate(damageNumberPrefab, hitPoint, Quaternion.identity);
        instance.SetDamage(damage, isHeadshot);
    }

    #endregion

    #region Hit Flash

    private void CacheHitFlashMaterials()
    {
        enemyRenderers = GetComponentsInChildren<Renderer>(true);

        originalMaterials = new Material[enemyRenderers.Length][];
        originalColors = new Color[enemyRenderers.Length][];
        colorProperties = new string[enemyRenderers.Length][];

        for (int i = 0; i < enemyRenderers.Length; i++)
        {
            Material[] materials = enemyRenderers[i].materials;

            originalMaterials[i] = materials;
            originalColors[i] = new Color[materials.Length];
            colorProperties[i] = new string[materials.Length];

            for (int j = 0; j < materials.Length; j++)
            {
                Material mat = materials[j];
                if (mat == null) continue;

                // urp and standard shaders
                string property = null;
                if (mat.HasProperty("_BaseColor")) property = "_BaseColor";
                else if (mat.HasProperty("_Color")) property = "_Color";

                colorProperties[i][j] = property;

                if (property != null)
                    originalColors[i][j] = mat.GetColor(property);
            }
        }
    }

    private void PlayHitFlash()
    {
        if (hitFlashCoroutine != null)
            StopCoroutine(hitFlashCoroutine);

        hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        SetHitFlashColor(hitFlashColor);
        yield return new WaitForSeconds(hitFlashDuration);
        RestoreOriginalColors();
        hitFlashCoroutine = null;
    }

    private void SetHitFlashColor(Color color)
    {
        for (int i = 0; i < originalMaterials.Length; i++)
        {
            for (int j = 0; j < originalMaterials[i].Length; j++)
            {
                Material mat = originalMaterials[i][j];
                if (mat == null || colorProperties[i][j] == null) continue;
                mat.SetColor(colorProperties[i][j], color);
            }
        }
    }

    private void RestoreOriginalColors()
    {
        for (int i = 0; i < originalMaterials.Length; i++)
        {
            for (int j = 0; j < originalMaterials[i].Length; j++)
            {
                Material mat = originalMaterials[i][j];
                if (mat == null || colorProperties[i][j] == null) continue;
                mat.SetColor(colorProperties[i][j], originalColors[i][j]);
            }
        }
    }

    #endregion

    #region Debug

    private void OnDrawGizmosSelected()
    {
        if (!debugGizmos || !Application.isPlaying) return;

        Gizmos.color = climbing ? new Color(1f, 0.55f, 0f) : (grounded ? Color.green : Color.cyan);
        Gizmos.DrawLine(transform.position, transform.position + DesiredMoveDirection * 1.5f);

        if (climbing)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, transform.position + lastWallNormal);
        }

        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position, transform.position + smoothedNormal);
    }

    #endregion
}