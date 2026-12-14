using UnityEngine;

public static class CameraShakeEvents
{
    public static event System.Action<float, float> OnShakeRequested; // magnitud, duracion
    public static void Trigger(float magnitude, float duration) => OnShakeRequested?.Invoke(magnitude, duration);
}

public class PlayerCamera : MonoBehaviour
{
    [Header("Referencias")]
    public Transform cameraTransform;
    public Transform cameraHolder;
    public PlayerController playerController;
    public Camera playerCamera;

    [Header("Sensibilidad")]
    public float sensitivity = 2.5f;
    [Range(0f, 0.95f)]
    public float smoothing = 0.08f;

    [Header("Limites de pitch")]
    public float pitchMin = -80f;
    public float pitchMax = 80f;

    [Header("Headbob")]
    public Vector2 walkBobSpeed = new Vector2(6f, 10f);
    public Vector2 walkBobIntensity = new Vector2(0.01f, 0.025f); 
    public Vector2 crouchBobSpeed = new Vector2(4f, 6f);
    public Vector2 crouchBobIntensity = new Vector2(0.006f, 0.012f);
    public float bobTransitionSpeed = 6f;

    [Header("Breathing")]
    public float breathingSpeed = 1.1f; // ciclos por segundo
    public float breathingIntensity = 0.006f; // se atenua solo cuando el headbob toma el control

    [Header("Landing Impact")]
    public float landingImpactMultiplier = 0.08f; // cuanto baja por metro de caida
    public float maxLandingDip = 0.25f;
    public float landingImpactSpeed = 12f; // que tan rapido baja de golpe al aterrizar
    public float landingRecoverySpeed = 8f;

    [Header("Agacharse (camara)")]
    public float crouchCameraDrop = 0.5f; // cuanto baja la camara al agacharte
    public float crouchCameraSpeed = 8f;

    [Header("Recoil")]
    public float recoilRecoverySpeed = 6f; // que tan rapido vuelve a apuntar al centro
    public float recoilSnappiness = 25f; // que tan rapido pega el kick inicial
    public float recoilShakeMagnitude = 0.03f;
    public float recoilShakeDuration = 0.12f;

    [Header("Dynamic Tilt")]
    public float tiltAmount = 3f; // grados maximos al strafear
    public float tiltSpeed = 8f;
    public float tiltMaxSpeed = 8f; // velocidad lateral a la que el tilt satura

    [Header("Screen Shake")]
    public float shakeFrequency = 22f;
    public float shakeRotationScale = 4f; // multiplica el shake para el roll

    [Header("FOV")]
    public float normalFOV = 75f;
    public float runningFOV = 85f;
    public float airFOV = 90f;
    [Range(0f, 20f)]
    public float speedFOV;

    #region Estado interno

    float yaw;
    float pitch;
    Vector2 rawInput;
    Vector2 smoothInput;

    float elapsedTimeWalking;
    float bobTransition;
    Vector2 currentBobSpeed;
    Vector2 currentBobIntensity;
    Vector3 breathingOffset;

    float landingDip;
    float landingDipTarget;
    bool landingRecovering;

    float crouchOffset;

    float recoilPitchCurrent;
    float recoilPitchTarget;

    float currentTilt;

    float shakeTimer;
    float shakeDuration;
    float shakeMagnitude;
    Vector3 shakePositionOffset;
    float shakeRotationOffset;
    float shakeSeedX, shakeSeedY, shakeSeedZ;

    #endregion

    public Vector3 HolderBaseLocalPosition { get; private set; }
    public void SetHolderBasePosition(Vector3 pos) => HolderBaseLocalPosition = pos;
    public void SetSensitivity(float value) => sensitivity = value;

    #region Unity Callbacks

    void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (cameraHolder == null && cameraTransform != null)
            cameraHolder = cameraTransform.parent != null ? cameraTransform.parent : cameraTransform;
        if (playerController == null)
            playerController = GetComponentInParent<PlayerController>();

        if (cameraHolder != null)
            SetHolderBasePosition(cameraHolder.localPosition);

        yaw = transform.eulerAngles.y;
        pitch = cameraTransform != null ? cameraTransform.localEulerAngles.x : 0f;
        if (pitch > 180f) pitch -= 360f;

        currentBobSpeed = walkBobSpeed;
        currentBobIntensity = walkBobIntensity;

        shakeSeedX = Random.value * 100f;
        shakeSeedY = Random.value * 100f;
        shakeSeedZ = Random.value * 100f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Start()
    {
        if (SettingsManager.Instance != null) SetSensitivity(SettingsManager.Instance.Sensitivity);
    }

    void OnEnable()
    {
        if (playerController != null)
            playerController.Movement.OnLanded += HandleLanded;
        CameraShakeEvents.OnShakeRequested += TriggerScreenShake;
    }

    void OnDisable()
    {
        if (playerController != null)
            playerController.Movement.OnLanded -= HandleLanded;
        CameraShakeEvents.OnShakeRequested -= TriggerScreenShake;
    }

    void Update()
    {
        rawInput.x = Input.GetAxisRaw("Mouse X") * sensitivity;
        rawInput.y = Input.GetAxisRaw("Mouse Y") * sensitivity;
        smoothInput = Vector2.Lerp(rawInput, smoothInput, smoothing);
        yaw += smoothInput.x;
        pitch -= smoothInput.y;
        pitch = Mathf.Clamp(pitch, pitchMin, pitchMax);

        UpdateFOV();
        UpdateHeadbob();
        UpdateBreathing();
        UpdateLandingRecovery();
        UpdateCrouchOffset();
        UpdateRecoil();
        UpdateDynamicTilt();
        UpdateScreenShake();

        ApplyRotation();
        ApplyHolderOffset();
    }

    #endregion

    #region Aplicacion final

    void ApplyRotation()
    {
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cameraTransform == null) return;

        // pitch base + kick de recoil (resta porque un kick positivo levanta la mira) + shake de roll
        float finalPitch = pitch - recoilPitchCurrent + shakeRotationOffset;
        cameraTransform.localRotation = Quaternion.Euler(finalPitch, 0f, currentTilt);
    }

    void ApplyHolderOffset()
    {
        if (cameraHolder == null) return;

        Vector3 bobOffset = new Vector3(
            Mathf.Sin(elapsedTimeWalking * currentBobSpeed.x) * currentBobIntensity.x * bobTransition,
            Mathf.Sin(elapsedTimeWalking * currentBobSpeed.y) * currentBobIntensity.y * bobTransition,
            0f);

        Vector3 verticalOffset = new Vector3(0f, landingDip + crouchOffset, 0f);

        cameraHolder.localPosition = HolderBaseLocalPosition + bobOffset + breathingOffset + verticalOffset + shakePositionOffset;
    }

    #endregion

    #region FOV

    void UpdateFOV()
    {
        float speed = playerController.Movement.Velocity.magnitude;
        float maxSpeed = 25f;
        float t = Mathf.Clamp01(speed / maxSpeed);
        float targetFOV = Mathf.Lerp(normalFOV, airFOV, t);
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, speedFOV * Time.deltaTime);
    }

    #endregion

    #region Headbob

    void UpdateHeadbob()
    {
        Vector3 flatVelocity = playerController.Movement.Velocity;
        flatVelocity.y = 0f;
        float lateralSpeed = flatVelocity.magnitude;

        bool shouldBob = playerController.Movement.IsGrounded && lateralSpeed > 0.05f;
        Vector2 targetSpeed = walkBobSpeed;
        Vector2 targetIntensity = walkBobIntensity;

        switch (playerController.Movement.State)
        {           
            case PlayerState.Sliding:
                targetSpeed = crouchBobSpeed;
                targetIntensity = crouchBobIntensity;
                break;
            case PlayerState.Walking:
                break; // ya son los valores default de arriba
            default:
                shouldBob = false;
                break;
        }

        currentBobSpeed = Vector2.Lerp(currentBobSpeed, targetSpeed, bobTransitionSpeed * Time.deltaTime);
        currentBobIntensity = Vector2.Lerp(currentBobIntensity, targetIntensity, bobTransitionSpeed * Time.deltaTime);
        bobTransition = Mathf.Lerp(bobTransition, shouldBob ? 1f : 0f, bobTransitionSpeed * Time.deltaTime);

        elapsedTimeWalking += lateralSpeed * Time.deltaTime;
    }

    #endregion

    #region Breathing

    void UpdateBreathing()
    {
        float weight = 1f - bobTransition; // el headbob la tapa apenas te mueves
        float y = Mathf.Sin(Time.time * breathingSpeed) * breathingIntensity;
        breathingOffset = new Vector3(0f, y * weight, 0f);
    }

    #endregion

    #region Landing Impact

    void UpdateLandingRecovery()
    {
        if (!landingRecovering)
        {
            landingDip = Mathf.MoveTowards(landingDip, landingDipTarget, landingImpactSpeed * Time.deltaTime);
            if (Mathf.Approximately(landingDip, landingDipTarget))
            {
                landingRecovering = true;
                landingDipTarget = 0f;
            }
        }
        else
        {
            landingDip = Mathf.Lerp(landingDip, landingDipTarget, landingRecoverySpeed * Time.deltaTime);
        }
    }

    void HandleLanded(float fallHeight)
    {
        float dip = Mathf.Clamp(fallHeight * landingImpactMultiplier, 0f, maxLandingDip);
        landingDipTarget = -dip;
        landingRecovering = false;
    }

    #endregion

    #region Agacharse

    void UpdateCrouchOffset()
    {
        float target = playerController.Movement.IsCrouching ? -crouchCameraDrop : 0f;
        crouchOffset = Mathf.Lerp(crouchOffset, target, crouchCameraSpeed * Time.deltaTime);
    }

    #endregion

    #region Recoil

    public void AddRecoil(float pitchKick)
    {
        recoilPitchTarget += pitchKick;
        TriggerScreenShake(recoilShakeMagnitude, recoilShakeDuration); // el "mover un poquito todo" al disparar
    }

    void UpdateRecoil()
    {
        recoilPitchTarget = Mathf.Lerp(recoilPitchTarget, 0f, recoilRecoverySpeed * Time.deltaTime);
        recoilPitchCurrent = Mathf.Lerp(recoilPitchCurrent, recoilPitchTarget, recoilSnappiness * Time.deltaTime);
    }

    #endregion

    #region Dynamic Tilt

    void UpdateDynamicTilt()
    {
        Vector3 localVelocity = transform.InverseTransformDirection(playerController.Movement.Velocity);
        float normalizedLateral = Mathf.Clamp(localVelocity.x / tiltMaxSpeed, -1f, 1f);
        float targetTilt = -normalizedLateral * tiltAmount;
        currentTilt = Mathf.Lerp(currentTilt, targetTilt, tiltSpeed * Time.deltaTime);
    }

    #endregion

    #region Screen Shake

    public void TriggerScreenShake(float magnitude, float duration)
    {
        shakeMagnitude = magnitude;
        shakeDuration = duration;
        shakeTimer = duration;
    }

    void UpdateScreenShake()
    {
        if (shakeTimer <= 0f)
        {
            shakePositionOffset = Vector3.zero;
            shakeRotationOffset = 0f;
            return;
        }

        shakeTimer -= Time.deltaTime;
        float falloff = Mathf.Clamp01(shakeTimer / shakeDuration);
        falloff *= falloff; // ease-out, pega fuerte al inicio y se apaga rapido al final

        float t = Time.time * shakeFrequency;
        float x = (Mathf.PerlinNoise(shakeSeedX, t) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(shakeSeedY, t) - 0.5f) * 2f;
        float z = (Mathf.PerlinNoise(shakeSeedZ, t) - 0.5f) * 2f;

        shakePositionOffset = new Vector3(x, y, 0f) * shakeMagnitude * falloff;
        shakeRotationOffset = z * shakeMagnitude * shakeRotationScale * falloff;
    }

    #endregion


}