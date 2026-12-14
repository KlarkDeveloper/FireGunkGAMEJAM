using System.Collections.Generic;
using UnityEngine;

public enum PlayerState
{
    Idle,
    Walking,
    Running,
    Sliding,
    Airborne,
    Grappling,
    SwingMomentum,
    Frozen,
    Dead
}

[System.Serializable]
public class PlayerSoundSet
{
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 1f;

    private AudioClip lastClip;

    public AudioClip PickClip()
    {
        if (clips == null || clips.Length == 0) return null;

        int valid = 0;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) valid++;
        }

        if (valid == 0) return null;

        bool avoidLast = valid > 1 && lastClip != null;
        int candidates = 0;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null && !(avoidLast && clips[i] == lastClip)) candidates++;
        }

        if (candidates == 0)
        {
            avoidLast = false;
            candidates = valid;
        }

        int pick = Random.Range(0, candidates);
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null || (avoidLast && clips[i] == lastClip)) continue;

            if (pick == 0)
            {
                lastClip = clips[i];
                return clips[i];
            }
            pick--;
        }

        return null;
    }
}

[System.Serializable]
public class FootstepSoundSet : PlayerSoundSet
{
    public float stepDistance = 2.2f;
    public float minSpeed = 0.5f;
    public float minInterval = 0.15f;
}

[System.Serializable]
public class LandingSoundSet : PlayerSoundSet
{
    public float minFallSpeed = 2.5f;
    public float minAirTime = 0.1f;
}

[System.Serializable]
public class SlideSoundSet : PlayerSoundSet
{
    public float repeatInterval = 0.5f;
}

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovement : MonoBehaviour
{
    #region Configuracion

    [Header("Movimiento")]
    public float speed = 5f;
    public float terminalFallSpeed = 40f;
    public float maxHorizontalSpeed = 28f;

    [Header("Salto")]
    public float jumpVelocity = 4.5f;
    public float coyoteTime = 0.15f;
    public float jumpBufferTime = 0.15f;
    public int extraJumps = 1;

    [Header("Agacharse (collider)")]
    public KeyCode crouchKey = KeyCode.LeftControl;
    public CapsuleCollider playerCollider;
    public float crouchHeight = 0.8f;
    [Range(0.4f, 1f)]
    public float crouchRadiusScale = 0.75f;
    public float crouchTransitionSpeed = 10f;
    public float crouchWalkSpeed = 2f;
    public bool canWalkWhileCrouched = false;

    [Header("Slide (deslizamiento)")]
    public float minSlideSpeed = 3f;
    public float slideImpulse = 7f;
    public float maxSlideSpeed = 14f;
    public float slideDeceleration = 10f;
    public float slideStopSpeed = 0.4f;
    public float slideJumpMultiplier = 1.2f;

    [Header("Slide en pendientes")]
    public float slideSlopeAcceleration = 20f;
    [Range(1f, 45f)]
    public float slideSlopeFrictionFadeAngle = 15f;
    public float slideUphillBrake = 1f;
    public float slideTimeRampMax = 2f;
    public float slideTimeRampDuration = 1.5f;
    public float slideSlopeSmoothing = 12f;

    [Header("Inercia (velocidad que sobra del slide)")]
    public float momentumGroundFriction = 6f;
    public float momentumGroundDrag = 0.8f;
    public float momentumAirFriction = 0.5f;
    public float momentumAirDrag = 0.15f;
    public float momentumCounterSteerDrain = 25f;
    public float wallImpactThreshold = 4f;
    [Range(0f, 1f)]
    public float wallImpactMomentumLoss = 0.35f;

    [Header("Checar el suelo")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.3f;
    public LayerMask groundMask;

    [Header("Pendientes")]
    [Range(10f, 80f)]
    public float maxWalkableAngle = 50f;
    public float groundProbeLift = 0.3f;
    public float groundProbeDistance = 0.4f;
    public float ledgeStickSpeed = 2f;
    public float groundNormalSmoothing = 20f;

    [Header("Camara")]
    public Transform cameraYawSource;

    [Header("Elevacion en partes pequeñas")]
    public bool enableStepClimb = true;
    public float stepHeight = 0.3f;
    public float stepCheckDistance = 0.3f;
    public float stepSmooth = 6f;

    [Header("Fuerzas externas")]
    public float externalVelocityDamping = 3f;
    public float pushForceMultiplier = 1f;
    public float minPushSpeed = 1f;
    public float maxPushSpeed = 12f;

    [Header("Referencias")]
    public Rigidbody rb;

    [Header("Footsteps Audio")]
    public FootstepSoundSet footstepSounds = new FootstepSoundSet();

    [Header("Landing Audio")]
    public LandingSoundSet landingSounds = new LandingSoundSet();

    [Header("Jump Audio")]
    public PlayerSoundSet jumpSounds = new PlayerSoundSet();

    [Header("Slide Audio")]
    public SlideSoundSet slideSounds = new SlideSoundSet();

    #endregion

    #region Estado interno

    private const float GroundAngleHysteresis = 3f;
    private const float NormalSnapAngle = 10f;
    private const float GroundNormalGrace = 0.1f;

    private Vector3 velocity;
    private Vector3 momentum;
    private Vector3 externalVelocity;
    private Vector3 finalHorizontal;
    private bool isGrounded;

    private float standingHeight;
    private float standingRadius;
    private Vector3 standingCenter;
    private Vector3 crouchCenter;
    private float crouchRadius;

    private Vector3 groundNormal = Vector3.up;
    private Vector3 lastGroundNormal = Vector3.up;
    private float lastGroundNormalTime = -999f;
    private float groundAngle;
    private bool hasGroundNormal;

    private readonly List<Vector3> touchingWallNormals = new List<Vector3>();
    private bool touchingCeiling;
    private bool isSteppingUp;

    private bool isStateForced;

    private bool isFrozen;
    private float frozenUntil;

    private float lastGroundedTime = -999f;
    private float lastJumpPressedTime = -999f;
    private int extraJumpsUsed;

    private bool holdingCrouch;
    private bool slideRequested;
    private bool isSliding;
    private bool wasSliding;
    private bool crouchBlocked;

    private float smoothedSlopeDrive;
    private float slideDownhillTime;

    private float airTime;
    private Vector3 lastFootstepPosition;
    private float stepAccumulator;
    private float lastStepTime = -999f;
    private float nextSlideSoundTime;

    #endregion

    #region Propiedades publicas

    public Vector3 Velocity => new Vector3(finalHorizontal.x, velocity.y, finalHorizontal.z);
    public Vector3 Momentum => momentum;
    public float HorizontalSpeed => finalHorizontal.magnitude;
    public bool IsGrounded => isGrounded;
    public Vector3 GroundNormal => groundNormal;
    public float GroundAngle => groundAngle;
    public bool IsCrouching { get; private set; }
    public bool IsSliding => isSliding;
    public bool IsFrozen => isFrozen;
    public int ExtraJumpsLeft => Mathf.Max(0, extraJumps - extraJumpsUsed);
    public PlayerState State { get; private set; } = PlayerState.Idle;
    public bool ControlEnabled { get; private set; } = true;

    #endregion

    #region Eventos

    public event System.Action<PlayerState, PlayerState> OnStateChanged;
    public event System.Action<float> OnLanded;
    public event System.Action OnFrozen;
    public event System.Action OnUnfrozen;

    #endregion

    #region Unity Callbacks

    void Awake()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();

        rb.freezeRotation = true;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        if (rb.interpolation == RigidbodyInterpolation.None)
            rb.interpolation = RigidbodyInterpolation.Interpolate;

        lastFootstepPosition = rb.position;

        if (playerCollider == null)
            playerCollider = GetComponent<CapsuleCollider>();

        if (playerCollider != null)
        {
            standingHeight = playerCollider.height;
            standingRadius = playerCollider.radius;
            standingCenter = playerCollider.center;

            crouchRadius = standingRadius * crouchRadiusScale;
            crouchHeight = Mathf.Clamp(crouchHeight, crouchRadius * 2f, standingHeight);

            crouchCenter = new Vector3(
                standingCenter.x,
                standingCenter.y - (standingHeight - crouchHeight) * 0.5f,
                standingCenter.z);

            if (playerCollider.sharedMaterial == null)
            {
                playerCollider.material = new PhysicMaterial("PlayerFrictionless")
                {
                    dynamicFriction = 0f,
                    staticFriction = 0f,
                    bounciness = 0f,
                    frictionCombine = PhysicMaterialCombine.Minimum,
                    bounceCombine = PhysicMaterialCombine.Minimum
                };
            }
        }
    }

    void Update()
    {
        if (!ControlEnabled) return;

        if (!isFrozen)
        {
            bool jumpPressed = Input.GetButtonDown("Jump");

            if (jumpPressed)
                lastJumpPressedTime = Time.time;

            TryConsumeJump(jumpPressed);
        }

        HandleCrouchInput();
    }

    void TryConsumeJump(bool jumpPressed)
    {
        bool withinCoyoteWindow = Time.time - lastGroundedTime <= coyoteTime;
        bool withinBufferWindow = Time.time - lastJumpPressedTime <= jumpBufferTime;

        if (withinCoyoteWindow && withinBufferWindow)
        {
            Jump(true);
        }
        else if (jumpPressed && !withinCoyoteWindow && extraJumpsUsed < extraJumps)
        {
            extraJumpsUsed++;
            Jump(false);
        }
    }

    void Jump(bool fromGround)
    {
        float jumpSpeed = jumpVelocity;

        if (isSliding)
        {
            if (fromGround)
                jumpSpeed *= slideJumpMultiplier;

            isSliding = false;
            slideRequested = false;
        }

        velocity.y = Mathf.Max(velocity.y, jumpSpeed);

        lastGroundedTime = -999f;
        lastJumpPressedTime = -999f;

        PlaySet(jumpSounds);
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        if (isFrozen && Time.time >= frozenUntil)
            UnfreezePlayer();

        if (cameraYawSource != null)
        {
            Quaternion yawRotation = Quaternion.Euler(0f, cameraYawSource.eulerAngles.y, 0f);
            rb.MoveRotation(yawRotation);
        }

        bool wasGrounded = isGrounded;
        bool physicallyGrounded = ProbeGround(wasGrounded, dt);

        isGrounded = physicallyGrounded && velocity.y <= 0.05f;

        if (isGrounded)
        {
            lastGroundedTime = Time.time;
            extraJumpsUsed = 0;

            if (!wasGrounded)
            {
                float impact = Mathf.Abs(velocity.y);
                OnLanded?.Invoke(impact);
                PlayLandingSound(impact);
            }

            airTime = 0f;
        }
        else
        {
            airTime += dt;
        }

        if (isSliding && Time.time - lastGroundedTime > coyoteTime)
            isSliding = false;

        if (touchingCeiling && velocity.y > 0f)
            velocity.y = 0f;

        float inputX = 0f;
        float inputZ = 0f;
        if (!isFrozen)
        {
            inputX = Input.GetAxisRaw("Horizontal");
            inputZ = Input.GetAxisRaw("Vertical");
        }
        Vector3 direction = (transform.right * inputX + transform.forward * inputZ).normalized;

        TryStartSlide(direction);

        bool inputLocked = IsCrouching && (isSliding || (holdingCrouch && !canWalkWhileCrouched && isGrounded));

        if (wasSliding && !isSliding)
            EndSlideToMomentum();

        Vector3 stepDirection = direction;
        if (inputLocked)
        {
            Vector3 slideDir = new Vector3(velocity.x, 0f, velocity.z);
            stepDirection = slideDir.sqrMagnitude > 0.25f ? slideDir.normalized : Vector3.zero;
        }

        float stepClimbVelocity = 0f;
        if (enableStepClimb && isGrounded && !isFrozen)
            stepClimbVelocity = HandleStepClimb(stepDirection, dt);
        else
            isSteppingUp = false;

        if (isFrozen)
        {
            velocity.x = 0f;
            velocity.z = 0f;
            momentum = Vector3.zero;
        }
        else if (IsCrouching)
        {
            if (inputLocked)
                HandleSlide(dt);
            else
                HandleCrouchWalk(direction);
        }
        else if (direction.sqrMagnitude > 0f)
        {
            velocity.x = direction.x * speed;
            velocity.z = direction.z * speed;
        }
        else
        {
            velocity.x = 0f;
            velocity.z = 0f;
        }

        bool hasMoveInput = direction.sqrMagnitude > 0.01f;

        EvaluateState(hasMoveInput);

        UpdateFootsteps(hasMoveInput && !inputLocked, dt);
        UpdateSlideSoundLoop();

        UpdateMomentum(dt, inputLocked ? Vector3.zero : direction);

        if (touchingWallNormals.Count > 0 && !isSteppingUp)
            CancelVelocityIntoWalls();

        Vector3 horizontal = ComposeHorizontal();
        finalHorizontal = horizontal;
        float verticalOut;

        if (isGrounded)
        {
            velocity.y = 0f;
            verticalOut = hasGroundNormal ? SlopeFollowVelocity(horizontal, groundNormal) : -ledgeStickSpeed;

            if (isSteppingUp)
                verticalOut = Mathf.Max(verticalOut, stepClimbVelocity);
        }
        else
        {
            velocity.y += Physics.gravity.y * dt;
            velocity.y = Mathf.Max(velocity.y, -terminalFallSpeed);
            verticalOut = velocity.y;
        }

        externalVelocity = Vector3.Lerp(externalVelocity, Vector3.zero, externalVelocityDamping * dt);

        if (isFrozen)
            externalVelocity = Vector3.zero;

        rb.velocity = new Vector3(horizontal.x, verticalOut, horizontal.z) + externalVelocity;

        ApplyCrouchToCollider();

        wasSliding = isSliding;

        touchingWallNormals.Clear();
        touchingCeiling = false;
    }

    #endregion

    #region Maquina de Estados

    public void ForceState(PlayerState state)
    {
        isStateForced = true;
        SetState(state);
    }

    public void ClearForcedState()
    {
        isStateForced = false;
    }

    void SetState(PlayerState newState)
    {
        if (newState == State) return;
        PlayerState previous = State;
        State = newState;
        OnStateChanged?.Invoke(previous, newState);
    }

    void EvaluateState(bool isMoving)
    {
        if (isStateForced) return;

        if (isFrozen) { SetState(PlayerState.Frozen); return; }
        if (isSliding || (IsCrouching && isGrounded)) { SetState(PlayerState.Sliding); return; }
        if (!isGrounded) { SetState(PlayerState.Airborne); return; }
        if (isMoving) { SetState(PlayerState.Walking); return; }
        SetState(PlayerState.Idle);
    }

    public void SetControlEnabled(bool enabled)
    {
        ControlEnabled = enabled;
    }

    #endregion

    #region Congelar

    public void FreezePlayer()
    {
        FreezePlayer(float.PositiveInfinity);
    }

    public void FreezePlayer(float duration)
    {
        if (duration <= 0f) return;
        if (State == PlayerState.Dead) return;

        float until = float.IsPositiveInfinity(duration) ? float.PositiveInfinity : Time.time + duration;

        if (isFrozen)
        {
            frozenUntil = Mathf.Max(frozenUntil, until);
            return;
        }

        isFrozen = true;
        frozenUntil = until;

        isSliding = false;
        slideRequested = false;
        slideDownhillTime = 0f;

        velocity.x = 0f;
        velocity.z = 0f;
        velocity.y = Mathf.Min(velocity.y, 0f);
        momentum = Vector3.zero;
        finalHorizontal = Vector3.zero;
        externalVelocity = Vector3.zero;

        if (!isStateForced)
            SetState(PlayerState.Frozen);

        OnFrozen?.Invoke();
    }

    public void UnfreezePlayer()
    {
        if (!isFrozen) return;

        isFrozen = false;
        frozenUntil = 0f;
        OnUnfrozen?.Invoke();
    }

    #endregion

    #region Deteccion de Suelo

    bool ProbeGround(bool wasGrounded, float dt)
    {
        hasGroundNormal = false;
        groundNormal = Vector3.up;
        groundAngle = 0f;

        if (groundCheck == null) return false;

        if (!Physics.CheckSphere(groundCheck.position, groundCheckRadius, groundMask))
            return false;

        bool recentNormal = wasGrounded && Time.time - lastGroundNormalTime <= GroundNormalGrace;

        Vector3 rawNormal;
        Vector3 origin = groundCheck.position + Vector3.up * groundProbeLift;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundProbeLift + groundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
            rawNormal = hit.normal;
        else if (recentNormal)
            rawNormal = lastGroundNormal;
        else
            return true;

        float angleLimit = maxWalkableAngle + (wasGrounded ? GroundAngleHysteresis : 0f);
        if (Vector3.Angle(Vector3.up, rawNormal) > angleLimit)
            return false;

        Vector3 normal = rawNormal;
        if (recentNormal && groundNormalSmoothing > 0f && Vector3.Angle(lastGroundNormal, rawNormal) < NormalSnapAngle)
            normal = Vector3.Slerp(lastGroundNormal, rawNormal, 1f - Mathf.Exp(-groundNormalSmoothing * dt)).normalized;

        lastGroundNormal = normal;
        lastGroundNormalTime = Time.time;

        groundNormal = normal;
        groundAngle = Vector3.Angle(Vector3.up, normal);
        hasGroundNormal = true;

        return true;
    }

    static float SlopeFollowVelocity(Vector3 h, Vector3 n)
    {
        if (n.y < 0.05f) return 0f;
        return -(h.x * n.x + h.z * n.z) / n.y;
    }

    #endregion

    #region Fuerzas Externas

    public void ApplyExternalForce(Vector3 impulse)
    {
        externalVelocity += impulse;
    }

    void OnCollisionEnter(Collision collision)
    {
        TryApplyPush(collision);
        CollectContacts(collision);
    }

    void TryApplyPush(Collision collision)
    {
        Rigidbody otherRb = collision.rigidbody;
        if (otherRb == null || otherRb.isKinematic) return;

        Vector3 toPlayer = rb.position - otherRb.position;
        float distance = toPlayer.magnitude;
        if (distance < 0.0001f) return;

        Vector3 pushDir = toPlayer / distance;

        float approachSpeed = Vector3.Dot(otherRb.velocity, pushDir);
        if (approachSpeed < minPushSpeed) return;

        float massRatio = Mathf.Clamp(otherRb.mass / rb.mass, 0f, 4f);
        Vector3 push = pushDir * approachSpeed * massRatio * pushForceMultiplier;

        if (push.magnitude > maxPushSpeed)
            push = push.normalized * maxPushSpeed;

        ApplyExternalForce(push);
    }

    #endregion

    #region Agacharse

    void HandleCrouchInput()
    {
        bool keyHeld = Input.GetKey(crouchKey);

        bool onGround = Time.time - lastGroundedTime <= coyoteTime;

        if (!keyHeld)
            crouchBlocked = false;
        else if (!onGround || (Input.GetKeyDown(crouchKey) && !isGrounded))
            crouchBlocked = true;

        holdingCrouch = keyHeld && !crouchBlocked;

        if (holdingCrouch && Input.GetKeyDown(crouchKey) && !isFrozen)
            slideRequested = true;

        if (holdingCrouch)
        {
            IsCrouching = true;
            return;
        }

        slideRequested = false;
        isSliding = false;

        if (IsCrouching && CanStandUp())
            IsCrouching = false;
    }

    bool CanStandUp()
    {
        if (playerCollider == null) return true;

        float checkDistance = standingHeight - crouchHeight;
        if (checkDistance <= 0f) return true;

        float castRadius = crouchRadius * 0.9f;
        Vector3 origin = transform.position + Vector3.up * (crouchHeight - castRadius);
        return !Physics.SphereCast(origin, castRadius, Vector3.up, out _, checkDistance, groundMask);
    }

    void ApplyCrouchToCollider()
    {
        if (playerCollider == null) return;

        float targetHeight = IsCrouching ? crouchHeight : standingHeight;
        float targetRadius = IsCrouching ? crouchRadius : standingRadius;
        Vector3 targetCenter = IsCrouching ? crouchCenter : standingCenter;

        float t = Mathf.Clamp01(crouchTransitionSpeed * Time.fixedDeltaTime);

        playerCollider.height = Mathf.Lerp(playerCollider.height, targetHeight, t);
        playerCollider.radius = Mathf.Lerp(playerCollider.radius, targetRadius, t);
        playerCollider.center = Vector3.Lerp(playerCollider.center, targetCenter, t);
    }

    void HandleCrouchWalk(Vector3 direction)
    {
        float moveSpeed = isGrounded ? crouchWalkSpeed : speed;

        if (direction.sqrMagnitude > 0f)
        {
            velocity.x = direction.x * moveSpeed;
            velocity.z = direction.z * moveSpeed;
        }
        else
        {
            velocity.x = Mathf.MoveTowards(velocity.x, 0f, speed);
            velocity.z = Mathf.MoveTowards(velocity.z, 0f, speed);
        }
    }

    #endregion

    #region Slide

    void TryStartSlide(Vector3 inputDirection)
    {
        if (!slideRequested) return;

        if (isFrozen || isSliding || !IsCrouching)
        {
            slideRequested = false;
            return;
        }

        slideRequested = false;

        if (!isGrounded) return;

        Vector3 horizontalVel = finalHorizontal;
        float currentSpeed = horizontalVel.magnitude;
        bool hasInput = inputDirection.sqrMagnitude > 0.0001f;

        Vector3 slideDirection;
        float carriedSpeed;

        if (hasInput)
        {
            slideDirection = inputDirection;
            carriedSpeed = Mathf.Max(currentSpeed, speed);
        }
        else if (currentSpeed >= minSlideSpeed)
        {
            slideDirection = horizontalVel / currentSpeed;
            carriedSpeed = currentSpeed;
        }
        else
        {
            return;
        }

        float startSpeed = Mathf.Min(carriedSpeed + slideImpulse, maxSlideSpeed);
        startSpeed = Mathf.Max(startSpeed, carriedSpeed);
        startSpeed = Mathf.Min(startSpeed, maxHorizontalSpeed);

        Vector3 startVelocity = slideDirection * startSpeed;

        velocity.x = startVelocity.x;
        velocity.z = startVelocity.z;
        momentum = Vector3.zero;
        slideDownhillTime = 0f;
        smoothedSlopeDrive = ComputeSlopeDrive(slideDirection);
        isSliding = true;

        PlaySet(slideSounds);
        nextSlideSoundTime = Time.time + (slideSounds != null ? slideSounds.repeatInterval : 0f);
    }

    void HandleSlide(float dt)
    {
        Vector3 horizontalVel = new Vector3(velocity.x, 0f, velocity.z);
        float currentSpeed = horizontalVel.magnitude;

        if (!isSliding && isGrounded)
        {
            velocity.x = Mathf.MoveTowards(velocity.x, 0f, speed);
            velocity.z = Mathf.MoveTowards(velocity.z, 0f, speed);
            slideDownhillTime = 0f;
            return;
        }

        if (!isSliding) return;

        if (isGrounded && currentSpeed > 0.0001f)
        {
            Vector3 dir = horizontalVel / currentSpeed;

            float drive = ComputeSlopeDrive(dir);
            smoothedSlopeDrive = Mathf.Lerp(smoothedSlopeDrive, drive, 1f - Mathf.Exp(-slideSlopeSmoothing * dt));

            float sinFade = Mathf.Max(0.01f, Mathf.Sin(slideSlopeFrictionFadeAngle * Mathf.Deg2Rad));
            float downhill01 = Mathf.Clamp01(smoothedSlopeDrive / sinFade);

            float acceleration = 0f;
            if (smoothedSlopeDrive > 0f)
            {
                slideDownhillTime += dt * downhill01;
                float t = Mathf.Clamp01(slideDownhillTime / Mathf.Max(0.01f, slideTimeRampDuration));
                float timeMultiplier = Mathf.Lerp(1f, Mathf.Max(1f, slideTimeRampMax), t * t * (3f - 2f * t));

                float taper = Mathf.Clamp01((maxHorizontalSpeed - currentSpeed) / Mathf.Max(0.01f, maxHorizontalSpeed * 0.25f));

                acceleration = slideSlopeAcceleration * smoothedSlopeDrive * timeMultiplier * taper;
            }
            else
            {
                slideDownhillTime = Mathf.Max(0f, slideDownhillTime - dt * 2f);
                acceleration = slideSlopeAcceleration * smoothedSlopeDrive * slideUphillBrake;
            }

            float friction = slideDeceleration * (1f - downhill01);

            currentSpeed += (acceleration - friction) * dt;
            currentSpeed = Mathf.Clamp(currentSpeed, 0f, maxHorizontalSpeed);

            if (currentSpeed <= slideStopSpeed)
            {
                currentSpeed = 0f;
                isSliding = false;
                slideDownhillTime = 0f;
            }

            horizontalVel = dir * currentSpeed;
        }

        velocity.x = horizontalVel.x;
        velocity.z = horizontalVel.z;
    }

    float ComputeSlopeDrive(Vector3 headingFlat)
    {
        if (!hasGroundNormal) return 0f;

        Vector3 downhill = new Vector3(groundNormal.x, 0f, groundNormal.z);
        float sin = downhill.magnitude;
        if (sin < 0.0001f || headingFlat.sqrMagnitude < 0.0001f) return 0f;

        float alignment = Vector3.Dot(headingFlat.normalized, downhill / sin);
        return sin * alignment;
    }

    #endregion

    #region Inercia

    void EndSlideToMomentum()
    {
        Vector3 slideHorizontal = new Vector3(velocity.x, 0f, velocity.z);

        velocity.x = 0f;
        velocity.z = 0f;
        slideDownhillTime = 0f;

        momentum = isFrozen ? Vector3.zero : slideHorizontal;
    }

    void UpdateMomentum(float dt, Vector3 inputDirection)
    {
        if (isFrozen || isSliding)
        {
            momentum = Vector3.zero;
            return;
        }

        float m = momentum.magnitude;
        if (m < 0.05f)
        {
            momentum = Vector3.zero;
            return;
        }

        float decel = isGrounded
            ? momentumGroundFriction + momentumGroundDrag * m
            : momentumAirFriction + momentumAirDrag * m;

        if (inputDirection.sqrMagnitude > 0f)
        {
            float opposition = Mathf.Clamp01(-Vector3.Dot(inputDirection, momentum / m));
            decel += momentumCounterSteerDrain * opposition;
        }

        float newM = Mathf.Max(0f, m - decel * dt);
        momentum *= newM / m;
    }

    Vector3 ComposeHorizontal()
    {
        Vector3 baseH = new Vector3(velocity.x, 0f, velocity.z);
        float m = momentum.magnitude;

        if (m > 0.0001f)
        {
            Vector3 momentumDir = momentum / m;
            float along = Vector3.Dot(baseH, momentumDir);
            if (along > 0f)
                baseH -= momentumDir * Mathf.Min(along, m);
        }

        Vector3 total = baseH + momentum;
        float magnitude = total.magnitude;

        if (magnitude > maxHorizontalSpeed && magnitude > 0.0001f)
        {
            float excess = magnitude - maxHorizontalSpeed;
            if (m > 0.0001f)
                momentum *= Mathf.Max(0f, m - excess) / m;

            total *= maxHorizontalSpeed / magnitude;
        }

        return total;
    }

    void CancelVelocityIntoWalls()
    {
        Vector3 horizontalVel = new Vector3(velocity.x, 0f, velocity.z);
        foreach (Vector3 normal in touchingWallNormals)
        {
            float intoWall = Vector3.Dot(horizontalVel, -normal);
            if (intoWall > 0f)
                horizontalVel += normal * intoWall;
        }
        velocity.x = horizontalVel.x;
        velocity.z = horizontalVel.z;

        if (momentum.sqrMagnitude < 0.0001f) return;

        Vector3 m = momentum;
        float impact = 0f;
        foreach (Vector3 normal in touchingWallNormals)
        {
            float intoWall = Vector3.Dot(m, -normal);
            if (intoWall > 0f)
            {
                impact = Mathf.Max(impact, intoWall);
                m += normal * intoWall;
            }
        }

        if (impact > wallImpactThreshold)
            m *= 1f - wallImpactMomentumLoss;

        m.y = 0f;
        momentum = m;
    }

    #endregion

    #region Escalones (Step Climb)

    float HandleStepClimb(Vector3 direction, float dt)
    {
        isSteppingUp = false;
        if (direction.sqrMagnitude < 0.01f) return 0f;
        if (playerCollider == null) return 0f;

        Vector3 feet = groundCheck != null ? groundCheck.position : transform.position;
        float radius = playerCollider.radius * 0.9f;

        Vector3 lowerOrigin = feet + Vector3.up * 0.05f;
        bool hitLower = Physics.SphereCast(lowerOrigin, radius, direction, out RaycastHit lowerHit, stepCheckDistance, groundMask);
        if (!hitLower) return 0f;

        if (Vector3.Angle(Vector3.up, lowerHit.normal) <= maxWalkableAngle) return 0f;

        Vector3 upperOrigin = feet + Vector3.up * stepHeight;
        bool hitUpper = Physics.SphereCast(upperOrigin, radius, direction, out _, stepCheckDistance, groundMask);
        if (hitUpper) return 0f;

        float forwardProbe = lowerHit.distance + 0.15f;
        Vector3 probeOrigin = feet + direction * forwardProbe + Vector3.up * (stepHeight + 0.05f);

        if (Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit surfaceHit, stepHeight + 0.2f, groundMask))
        {
            float rise = surfaceHit.point.y + 0.02f - rb.position.y;
            if (rise > 0f)
            {
                isSteppingUp = true;
                return Mathf.Min(stepSmooth, rise / dt);
            }
        }

        return 0f;
    }

    #endregion

    #region Colisiones con Paredes

    void OnCollisionStay(Collision collision)
    {
        CollectContacts(collision);
    }

    void CollectContacts(Collision collision)
    {
        float wallNormalY = Mathf.Cos((maxWalkableAngle + GroundAngleHysteresis) * Mathf.Deg2Rad);

        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;

            if (normal.y < -0.5f)
            {
                touchingCeiling = true;
            }
            else if (normal.y < wallNormalY)
            {
                Vector3 flat = new Vector3(normal.x, 0f, normal.z);
                if (flat.sqrMagnitude > 0.0001f)
                    AddWallNormalIfNew(flat.normalized);
            }
        }
    }

    void AddWallNormalIfNew(Vector3 normal)
    {
        foreach (Vector3 existing in touchingWallNormals)
        {
            if (Vector3.Dot(existing, normal) > 0.98f) return;
        }
        touchingWallNormals.Add(normal);
    }

    #endregion

    #region Audio

    void PlaySet(PlayerSoundSet set)
    {
        if (set == null || SoundManager.Instance == null) return;

        AudioClip clip = set.PickClip();
        if (clip == null) return;

        SoundManager.Instance.PlaySound(SoundCategory.SFX, clip, set.volume);
    }

    void PlayLandingSound(float impact)
    {
        LandingSoundSet set = landingSounds;
        if (set == null) return;
        if (airTime < set.minAirTime || impact < set.minFallSpeed) return;

        PlaySet(set);
    }

    void UpdateSlideSoundLoop()
    {
        SlideSoundSet set = slideSounds;
        if (set == null || set.repeatInterval <= 0f) return;
        if (!isSliding || !isGrounded) return;
        if (Time.time < nextSlideSoundTime) return;

        PlaySet(set);
        nextSlideSoundTime = Time.time + Mathf.Max(0.05f, set.repeatInterval);
    }

    void UpdateFootsteps(bool hasMoveInput, float dt)
    {
        Vector3 position = rb.position;
        float moved = new Vector2(position.x - lastFootstepPosition.x, position.z - lastFootstepPosition.z).magnitude;
        lastFootstepPosition = position;

        FootstepSoundSet set = footstepSounds;
        if (set == null) return;

        float stepDistance = Mathf.Max(0.1f, set.stepDistance);
        bool teleported = moved > maxHorizontalSpeed * dt * 2f;

        bool walking = hasMoveInput
            && isGrounded
            && !isSliding
            && !isFrozen
            && !teleported
            && moved / dt >= set.minSpeed;

        if (!walking)
        {
            stepAccumulator = stepDistance * 0.5f;
            return;
        }

        stepAccumulator += moved;
        if (stepAccumulator < stepDistance) return;

        stepAccumulator %= stepDistance;

        if (Time.time - lastStepTime < set.minInterval) return;

        lastStepTime = Time.time;
        PlaySet(set);
    }

    #endregion

    #region Debug

    void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;

        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);

        Vector3 origin = groundCheck.position + Vector3.up * groundProbeLift;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(origin, origin + Vector3.down * (groundProbeLift + groundProbeDistance));

        if (Application.isPlaying && hasGroundNormal)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(groundCheck.position, groundCheck.position + groundNormal);
        }
    }

    #endregion
}
