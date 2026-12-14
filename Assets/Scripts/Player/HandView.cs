using System;
using System.Collections.Generic;
using UnityEngine;

// Aqui se agregan los estados para el sprite visual de la mano, solo se agrega uno nuevo cuando se quiere cambiar
public enum HandSpriteState
{
    Idle,
    UsingTheStickyHand,
    glock_Normal,
    glock_Shotting,
    katana_idle,
    katana_attack,
    katana_protect
    //Aqui habra mas estados cuando el huevon de jeshua trabaje
}

[Serializable]
public struct HandAnimationFrame
{
    public Sprite sprite;
    [Tooltip("Deja en 0 para usar la duración por defecto del estado (Frame Duration).")]
    public float customDuration;
}

[Serializable]
public class HandStateDefinition
{
    public HandSpriteState state;

    [Tooltip("Sprite usado cuando el estado NO es una animación.")]
    public Sprite sprite;

    [Header("Pose del estado")]
    public Vector3 localPosition;
    public Vector3 localEulerRotation;
    public Vector3 localScale = Vector3.one;

    [Header("Transición al entrar en este estado")]
    [Min(0f)] public float transitionDuration = 0.15f;
    public AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Animación (opcional)")]
    public bool isAnimation;
    public HandAnimationFrame[] frames;
    [Min(0.001f)] public float frameDuration = 0.08f;
    public bool loop;
    [Range(0.1f, 3f)] public float playbackSpeed = 1f;

    [Header("Al terminar la animación")]
    [Tooltip("Si está activo, al terminar la animación se pasa automáticamente a 'Next State'.")]
    public bool transitionToNextState = true;
    public HandSpriteState nextState = HandSpriteState.Idle;

    [Header("Interrupción")]
    [Tooltip("Si está desactivado, esta animación debe terminar antes de poder cambiar de estado (las peticiones se encolan y se aplican al terminar).")]
    public bool interruptible = true;
    [Tooltip("Frame mínimo a partir del cual esta animación puede interrumpirse (si Interruptible está activo).")]
    public int minInterruptFrame = 0;
}

/// Pose visual de la mano: posicion, rotación y escala locales

internal struct HandPose
{
    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 Scale;

    public HandPose(Vector3 position, Quaternion rotation, Vector3 scale)
    {
        Position = position;
        Rotation = rotation;
        Scale = scale;
    }

    public static HandPose Lerp(HandPose a, HandPose b, float t)
    {
        return new HandPose(
            Vector3.LerpUnclamped(a.Position, b.Position, t),
            Quaternion.SlerpUnclamped(a.Rotation, b.Rotation, t),
            Vector3.LerpUnclamped(a.Scale, b.Scale, t));
    }
}

public class HandView : MonoBehaviour
{
    [Header("Referencias")]
    public PlayerMovement playerMovement;
    public SpriteRenderer spriteRenderer;
    [Tooltip("Transform usado como referencia para calcular el sway (normalmente la cámara). Si se deja vacío se usa el padre de este objeto.")]
    public Transform swayReferenceTransform;

    [Header("Estados de la mano")]
    public HandSpriteState defaultState = HandSpriteState.Idle;
    public HandStateDefinition[] states;

    [Header("Sway")]
    public Vector3 swayReturnTime = new Vector3(0.05f, 0.033f, 0.014f);
    public Vector3 maxSwayOffset = new Vector3(0.7f, 0.7f, 0.7f);
    [Range(0f, 1f)] public float rotationSwayAmount = 0.15f;
    [Range(0f, 1f)] public float positionSwayAmount = 1f;
    [Tooltip("Evita saltos bruscos cuando el juego sufre un hitch (frame largo).")]
    public float maxDeltaTimeStep = 0.05f;

    [Header("Inclinación por sway (tilt)")]
    public bool enableRotationTilt = true;
    public float tiltDegreesPerUnit = 15f;
    public float maxTiltAngle = 8f;

    [Header("Bob (movimiento al caminar)")]
    public Vector2 bobFrequency = new Vector2(1f, 2f);
    public Vector2 bobAmplitude = new Vector2(0.01f, 0.01f);
    public float bobBlendSpeed = 5f;
    public float bobPhaseSpeed = 6f;
    [Tooltip("Velocidad considerada 'máxima' para normalizar la intensidad del bob (permite que el sprint se sienta más intenso sin configuración extra).")]
    public float maxSpeedForBob = 6f;
    [Tooltip("Por debajo de esta velocidad el bob se apaga (evita temblor cerca de velocidad cero).")]
    public float minSpeedThreshold = 0.05f;

    [Header("Retroceso (recoil)")]
    [Tooltip("Multiplicador global del retroceso visual. La cantidad real viene del WeaponData de cada arma; esto sirve para bajarlo en general (por ejemplo al apuntar).")]
    [Min(0f)] public float recoilMultiplier = 1f;

    [Header("Debug (solo lectura en Play Mode)")]
    [SerializeField] private HandSpriteState debugCurrentState;
    [SerializeField] private bool debugIsPlayingAnimation;
    [SerializeField] private int debugCurrentFrame;
    [SerializeField][Range(0f, 1f)] private float debugAnimationProgress;
    [SerializeField] private Vector3 debugRecoilPosition;
    [SerializeField] private Vector3 debugRecoilRotation;

    public event Action<HandSpriteState, int> OnAnimationFrame;
    public event Action<HandSpriteState> OnAnimationFinished;

    public HandSpriteState CurrentState => currentState;
    public HandSpriteState CurrentSpriteState => currentState; // alias retrocompatible
    public bool IsPlayingAnimation => isPlayingAnimation;
    public int CurrentFrameIndex => currentFrameIndex;
    public float AnimationProgress =>
        (isPlayingAnimation && currentDef != null && currentDef.frames != null && currentDef.frames.Length > 0)
            ? (float)(currentFrameIndex + 1) / currentDef.frames.Length
            : 0f;

    private Dictionary<HandSpriteState, HandStateDefinition> stateLookup;
    private HandStateDefinition currentDef;
    private HandSpriteState currentState;
    private HandSpriteState? queuedState;

    // Transición de pose
    private HandPose fromPose;
    private HandPose targetPose;
    private HandPose currentBasePose;
    private float transitionTimer;
    private float transitionDuration = 0.0001f;
    private AnimationCurve transitionCurve;

    // Animación por frames
    private bool isPlayingAnimation;
    private int currentFrameIndex = -1;
    private float frameTimer;

    // Sway
    private Vector3 swayOffset;
    private float swayVelX, swayVelY, swayVelZ;
    private float currentTilt;
    private Vector3 lastRefForward;
    private Vector3 lastRefPosition;
    private bool hasReferenceHistory;

    // Bob
    private float bobWeight;
    private float bobPhase;
    private Vector3 bobOffset;

    // Recoil
    private Vector3 recoilTargetPos;
    private Vector3 recoilCurrentPos;
    private Vector3 recoilTargetRot;
    private Vector3 recoilCurrentRot;
    private float recoilSnappiness = 25f;
    private float recoilReturnSpeed = 8f;
    private float recoilHoldTimer;

    private void Awake()
    {
        if (playerMovement == null)
            playerMovement = GetComponentInParent<PlayerMovement>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        BuildStateLookup();

        HandPose initialPose = new HandPose(transform.localPosition, transform.localRotation, transform.localScale);
        fromPose = initialPose;
        targetPose = initialPose;
        currentBasePose = initialPose;

        if (stateLookup.Count > 0)
            RequestState(defaultState, force: true);
    }

    private void Start()
    {
        Transform reference = swayReferenceTransform != null ? swayReferenceTransform : transform.parent;
        if (reference != null)
        {
            lastRefForward = reference.forward;
            lastRefPosition = reference.position;
            hasReferenceHistory = true;
        }
    }

    private void Update()
    {
        if (isPlayingAnimation && currentDef != null)
            UpdateAnimation(Time.deltaTime);

        RefreshDebugInfo();
    }

    private void LateUpdate()
    {
        float delta = Time.deltaTime;
        UpdatePoseTransition(delta);
        UpdateSway(delta);
        UpdateBob(delta);
        UpdateRecoil(delta);
        ComposeFinalTransform();
    }

    public bool SetState(HandSpriteState newState, bool force = false) => RequestState(newState, force);

    public bool PlayAnimation(HandSpriteState newState, bool force = false) => RequestState(newState, force);

    public void SetHandSprite(HandSpriteState newState, bool force = false)
    {
        RequestState(newState, force);
    }

    public void DebugPlayState(HandSpriteState state)
    {
        RequestState(state, force: true);
    }

    public void AddRecoil(HandRecoilProfile profile, float holdDuration)
    {
        if (profile == null || !profile.enabled || recoilMultiplier <= 0f) return;

        recoilSnappiness = profile.snappiness;
        recoilReturnSpeed = profile.returnSpeed;

        Vector3 posKick = (profile.positionKick + RandomSymmetric(profile.positionRandomness)) * recoilMultiplier;
        Vector3 rotKick = (profile.rotationKick + RandomSymmetric(profile.rotationRandomness)) * recoilMultiplier;

        recoilTargetPos = ClampVector3(recoilTargetPos + posKick, profile.maxPositionOffset * recoilMultiplier);
        recoilTargetRot = ClampVector3(recoilTargetRot + rotKick, profile.maxRotationOffset * recoilMultiplier);

        recoilHoldTimer = Mathf.Max(recoilHoldTimer, holdDuration);
    }

    public void ResetRecoil()
    {
        recoilTargetPos = recoilCurrentPos = Vector3.zero;
        recoilTargetRot = recoilCurrentRot = Vector3.zero;
        recoilHoldTimer = 0f;
    }

    // ---------- Estados y animación ----------

    private void BuildStateLookup()
    {
        stateLookup = new Dictionary<HandSpriteState, HandStateDefinition>(states != null ? states.Length : 0);
        if (states == null) return;

        foreach (HandStateDefinition def in states)
        {
            if (def == null) continue;

            if (stateLookup.ContainsKey(def.state))
                Debug.LogWarning($"HandView: el estado {def.state} está duplicado, se usará la última definición encontrada.");

            stateLookup[def.state] = def;
        }
    }

    private bool RequestState(HandSpriteState newState, bool force)
    {
        if (stateLookup == null || !stateLookup.TryGetValue(newState, out HandStateDefinition def))
        {
            Debug.LogWarning($"HandView: no hay ninguna definición configurada para el estado {newState}.");
            return false;
        }

        if (!force && isPlayingAnimation && currentDef != null && currentState != newState)
        {
            bool canInterrupt = currentDef.interruptible && currentFrameIndex >= currentDef.minInterruptFrame;
            if (!canInterrupt)
            {
                queuedState = newState;
                return false;
            }
        }

        queuedState = null;
        BeginState(newState, def);
        return true;
    }

    private void BeginState(HandSpriteState newState, HandStateDefinition def)
    {
        fromPose = currentBasePose;
        targetPose = new HandPose(def.localPosition, Quaternion.Euler(def.localEulerRotation), def.localScale);
        transitionDuration = Mathf.Max(0.0001f, def.transitionDuration);
        transitionCurve = def.transitionCurve;
        transitionTimer = 0f;

        currentState = newState;
        currentDef = def;

        bool hasFrames = def.isAnimation && def.frames != null && def.frames.Length > 0;
        if (def.isAnimation && !hasFrames)
            Debug.LogWarning($"HandView: el estado {newState} está marcado como animación pero no tiene frames asignados.");

        if (hasFrames)
        {
            isPlayingAnimation = true;
            currentFrameIndex = 0;
            frameTimer = 0f;
            ApplyFrameSprite();
        }
        else
        {
            isPlayingAnimation = false;
            currentFrameIndex = -1;
            if (spriteRenderer != null && def.sprite != null)
                spriteRenderer.sprite = def.sprite;
        }
    }

    private void UpdateAnimation(float rawDelta)
    {
        float delta = rawDelta * Mathf.Max(0.01f, currentDef.playbackSpeed);
        frameTimer += delta;
        float frameDuration = GetFrameDuration(currentFrameIndex);

        int safety = 0;
        while (frameTimer >= frameDuration && safety < 64)
        {
            frameTimer -= frameDuration;
            currentFrameIndex++;

            if (currentFrameIndex >= currentDef.frames.Length)
            {
                if (currentDef.loop)
                {
                    currentFrameIndex = 0;
                }
                else
                {
                    currentFrameIndex = currentDef.frames.Length - 1;
                    FinishAnimation();
                    return;
                }
            }

            ApplyFrameSprite();
            frameDuration = GetFrameDuration(currentFrameIndex);
            safety++;
        }
    }

    private float GetFrameDuration(int frameIndex)
    {
        if (currentDef.frames == null || frameIndex < 0 || frameIndex >= currentDef.frames.Length)
            return currentDef.frameDuration;

        float custom = currentDef.frames[frameIndex].customDuration;
        return custom > 0f ? custom : currentDef.frameDuration;
    }

    private void ApplyFrameSprite()
    {
        if (spriteRenderer == null || currentDef?.frames == null) return;
        if (currentFrameIndex < 0 || currentFrameIndex >= currentDef.frames.Length) return;

        Sprite frameSprite = currentDef.frames[currentFrameIndex].sprite;
        if (frameSprite != null)
            spriteRenderer.sprite = frameSprite;

        OnAnimationFrame?.Invoke(currentState, currentFrameIndex);
    }

    private void FinishAnimation()
    {
        isPlayingAnimation = false;
        HandSpriteState finishedState = currentState;
        OnAnimationFinished?.Invoke(finishedState);

        if (queuedState.HasValue)
        {
            HandSpriteState next = queuedState.Value;
            queuedState = null;
            RequestState(next, force: true);
            return;
        }

        if (currentDef != null && currentDef.transitionToNextState)
            RequestState(currentDef.nextState, force: true);
    }

    // ---------- Pose / transición ----------

    private void UpdatePoseTransition(float delta)
    {
        if (transitionTimer < transitionDuration)
        {
            transitionTimer += delta;
            float t = Mathf.Clamp01(transitionTimer / transitionDuration);
            float eased = (transitionCurve != null && transitionCurve.length > 0) ? transitionCurve.Evaluate(t) : t;
            currentBasePose = HandPose.Lerp(fromPose, targetPose, eased);
        }
        else
        {
            currentBasePose = targetPose;
        }
    }

    // ---------- Sway ----------  

    private void UpdateSway(float delta)
    {
        Transform reference = swayReferenceTransform != null ? swayReferenceTransform : transform.parent;

        if (reference == null)
        {
            swayOffset = Vector3.zero;
            currentTilt = 0f;
            return;
        }

        if (!hasReferenceHistory)
        {
            lastRefForward = reference.forward;
            lastRefPosition = reference.position;
            hasReferenceHistory = true;
            return;
        }

        float clampedDelta = Mathf.Min(delta, maxDeltaTimeStep);

        Vector3 forwardDelta = reference.InverseTransformDirection(reference.forward - lastRefForward);
        Vector3 positionDelta = reference.InverseTransformDirection(reference.position - lastRefPosition);

        Vector3 inputSway = -(forwardDelta * rotationSwayAmount) - (positionDelta * positionSwayAmount);
        swayOffset = ClampVector3(swayOffset + inputSway, maxSwayOffset);

        swayOffset.x = Mathf.SmoothDamp(swayOffset.x, 0f, ref swayVelX, Mathf.Max(0.0001f, swayReturnTime.x), Mathf.Infinity, clampedDelta);
        swayOffset.y = Mathf.SmoothDamp(swayOffset.y, 0f, ref swayVelY, Mathf.Max(0.0001f, swayReturnTime.y), Mathf.Infinity, clampedDelta);
        swayOffset.z = Mathf.SmoothDamp(swayOffset.z, 0f, ref swayVelZ, Mathf.Max(0.0001f, swayReturnTime.z), Mathf.Infinity, clampedDelta);

        currentTilt = enableRotationTilt
            ? Mathf.Clamp(-swayOffset.x * tiltDegreesPerUnit, -maxTiltAngle, maxTiltAngle)
            : 0f;

        lastRefForward = reference.forward;
        lastRefPosition = reference.position;
    }

    private static Vector3 ClampVector3(Vector3 v, Vector3 max)
    {
        return new Vector3(
            Mathf.Clamp(v.x, -max.x, max.x),
            Mathf.Clamp(v.y, -max.y, max.y),
            Mathf.Clamp(v.z, -max.z, max.z));
    }

    // ---------- Bob ----------

    private void UpdateBob(float delta)
    {
        float rawSpeed = 0f;
        if (playerMovement != null && playerMovement.IsGrounded)
        {
            Vector3 flatVelocity = playerMovement.Velocity;
            flatVelocity.y = 0f;
            rawSpeed = flatVelocity.magnitude;
        }

        float speedRatio = maxSpeedForBob > 0f ? Mathf.Clamp01(rawSpeed / maxSpeedForBob) : 0f;
        float targetWeight = rawSpeed > minSpeedThreshold ? 1f : 0f;
        bobWeight = Mathf.MoveTowards(bobWeight, targetWeight, bobBlendSpeed * delta);

        bobPhase += delta * bobPhaseSpeed * speedRatio;
        float amount = bobWeight * speedRatio;

        bobOffset = new Vector3(
            Mathf.Sin(bobPhase * bobFrequency.x) * bobAmplitude.x * amount,
            Mathf.Sin(bobPhase * bobFrequency.y) * bobAmplitude.y * amount,
            0f);
    }

    // ---------- Recoil ----------

    private void UpdateRecoil(float delta)
    {
        float dt = Mathf.Min(delta, maxDeltaTimeStep);

        // Mientras dure el "hold" la mano no regresa
        if (recoilHoldTimer > 0f)
        {
            recoilHoldTimer -= dt;
        }
        else
        {
            float returnT = 1f - Mathf.Exp(-recoilReturnSpeed * dt);
            recoilTargetPos = Vector3.Lerp(recoilTargetPos, Vector3.zero, returnT);
            recoilTargetRot = Vector3.Lerp(recoilTargetRot, Vector3.zero, returnT);
        }

        // Interpolación exponencial: se ve igual a 30 o a 240 FPS.
        float snapT = 1f - Mathf.Exp(-recoilSnappiness * dt);
        recoilCurrentPos = Vector3.Lerp(recoilCurrentPos, recoilTargetPos, snapT);
        recoilCurrentRot = Vector3.Lerp(recoilCurrentRot, recoilTargetRot, snapT);
    }

    private static Vector3 RandomSymmetric(Vector3 range)
    {
        return new Vector3(
            UnityEngine.Random.Range(-range.x, range.x),
            UnityEngine.Random.Range(-range.y, range.y),
            UnityEngine.Random.Range(-range.z, range.z));
    }

    // ---------- Composicion final ----------

    private void ComposeFinalTransform()
    {
        transform.localPosition = currentBasePose.Position + swayOffset + bobOffset + recoilCurrentPos;
        transform.localRotation = currentBasePose.Rotation
                                  * Quaternion.Euler(recoilCurrentRot)
                                  * Quaternion.Euler(0f, 0f, currentTilt);
        transform.localScale = currentBasePose.Scale;
    }

    // ---------- Debug ----------

    private void RefreshDebugInfo()
    {
        debugCurrentState = currentState;
        debugIsPlayingAnimation = isPlayingAnimation;
        debugCurrentFrame = currentFrameIndex;
        debugAnimationProgress = AnimationProgress;
        debugRecoilPosition = recoilCurrentPos;
        debugRecoilRotation = recoilCurrentRot;
    }
}
