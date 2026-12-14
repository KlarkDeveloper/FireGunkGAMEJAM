using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public interface IEnemyDifficultyScaling
{
    void ApplyDifficultyFactor(float healthFactor, float damageFactor);
}

[Serializable]
public class ExtraEnemyType
{
    public string typeName = "Flying";
    public GameObject prefab;

    [Header("Unlock")]
    [Min(0)] public int unlockAtDifficultyMinute = 3; // real survival minute

    [Header("Weight (vs base enemy)")]
    [Min(0)] public int startWeight = 15;
    [Min(0)] public int weightPerMinute = 5;
    [Min(0)] public int weightCap = 45;

    [Header("Alive limit")]
    [Min(0)] public int maxAliveAtUnlock = 2;
    [Min(0)] public int extraAlivePerMinute = 1;
    [Min(0)] public int maxAliveCap = 12; // 0 = no limit

    [NonSerialized] public bool forceUnlocked;
}

public class EnemySpawner : MonoBehaviour
{
    #region Inspector

    [Header("References")]
    [SerializeField] private EnemyAI enemyPrefab;
    [SerializeField] private Transform player;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Transform enemyContainer;

    [Header("Enemy Types")]
    [Min(0)][SerializeField] private int baseWeight = 100;
    [SerializeField] private List<ExtraEnemyType> extraEnemyTypes = new List<ExtraEnemyType> { new ExtraEnemyType() };

    [Header("Global Difficulty")]
    [Min(0f)] public float difficulty = 0f; // extra %

    [Header("Pace")]
    [Min(0.1f)][SerializeField] private float spawnRate = 1f; // 1.5 = 50% faster
    [Min(1f)][SerializeField] private float rampMinutes = 10f; // start -> end values
    [SerializeField] private bool spawnOnStart = true;
    [Min(0f)][SerializeField] private float initialDelay = 1f;
    [Min(0.1f)][SerializeField] private float startInterval = 1.8f;
    [Min(0.1f)][SerializeField] private float endInterval = 0.5f;
    [Min(0.05f)][SerializeField] private float retryDelayOnFail = 0.3f;

    [Header("Group Size")]
    [SerializeField] private Vector2Int startGroup = new Vector2Int(3, 5);
    [SerializeField] private Vector2Int endGroup = new Vector2Int(7, 11);
    [Min(1)][SerializeField] private int groupSizeCap = 30;

    [Header("Alive Limit")]
    [Min(1)][SerializeField] private int startAliveLimit = 30;
    [Min(0)][SerializeField] private int aliveLimitPerMinute = 10;
    [Min(1)][SerializeField] private int aliveLimitCap = 150;

    [Header("Minimum Alive (instant refill)")]
    [Min(0)][SerializeField] private int startMinAlive = 8;
    [Min(0)][SerializeField] private int minAlivePerMinute = 3;
    [Min(0)][SerializeField] private int minAliveCap = 50;
    [Min(0.05f)][SerializeField] private float refillDelay = 0.3f;

    [Header("Horde")]
    [SerializeField] private bool hordeEnabled = true;
    [SerializeField] private Vector2 hordeEveryMinutes = new Vector2(3f, 5f);
    [Min(5f)][SerializeField] private float hordeDuration = 60f;
    [Min(0f)][SerializeField] private float hordeWarningTime = 5f;
    [Min(1f)][SerializeField] private float hordeSpawnRateMultiplier = 3f;
    [Min(1f)][SerializeField] private float hordeGroupMultiplier = 2f;
    [Min(1f)][SerializeField] private float hordeAliveMultiplier = 2.5f;
    [Min(1)][SerializeField] private int hordeAliveCap = 200; // performance limit
    [SerializeField] private TMP_Text hordeText;
    [SerializeField] private AudioClip hordeSound;
    [Range(0f, 1f)][SerializeField] private float hordeSoundVolume = 1f;

    [Header("Health Scaling")]
    [Min(1)][SerializeField] private int startHealthMultiplier = 1;
    [Min(0)][SerializeField] private int healthStepMinutes = 8; // +1x every N minutes
    [Min(1)][SerializeField] private int healthMultiplierCap = 15;
    [Min(0)][SerializeField] private int extraHealthPerMinute = 2;
    [Min(0)][SerializeField] private int extraHealthCap = 100;

    [Header("Damage Scaling")]
    [Min(1)][SerializeField] private int startDamageMultiplier = 1;
    [Min(0)][SerializeField] private int damageMultiplierEveryMinutes = 10;
    [Min(1)][SerializeField] private int damageMultiplierCap = 10;
    [Min(0)][SerializeField] private int extraDamagePerMinute = 1;
    [Min(0)][SerializeField] private int extraDamageCap = 20;

    [Header("Spawn Area")]
    [Min(0f)][SerializeField] private float minSpawnRadius = 12f;
    [Min(0f)][SerializeField] private float maxSpawnRadius = 25f;
    [SerializeField] private bool spawnGroupsTogether = true;
    [Min(0.5f)][SerializeField] private float groupSpreadRadius = 4f;
    [Min(1)][SerializeField] private int maxAttemptsPerEnemy = 12;

    [Header("Terrain")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Min(1f)][SerializeField] private float groundRaycastHeight = 20f;
    [Min(0f)][SerializeField] private float maxHeightDifference = 6f;
    [Range(0f, 89f)][SerializeField] private float maxSpawnSlope = 50f;

    [Header("Protections")]
    [Min(0f)][SerializeField] private float minEnemySpacing = 1.2f;
    [SerializeField] private LayerMask obstacleMask = 0;
    [Min(0.05f)][SerializeField] private float enemyClearanceRadius = 0.5f;
    [Min(0.1f)][SerializeField] private float enemyClearanceHeight = 2f;

    [Header("Camera View")]
    [SerializeField] private bool avoidCameraView = true;
    [Range(0f, 90f)][SerializeField] private float viewAvoidHalfAngle = 50f;
    [SerializeField] private bool allowIfOccluded = true;
    [SerializeField] private LayerMask lineOfSightMask = ~0;
    [Min(0)][SerializeField] private int relaxViewCheckAfterAttempts = 6;

    [Header("Debug")]
    [SerializeField] private bool logEnabled = false;
    [Min(0.5f)][SerializeField] private float logInterval = 5f;
    [SerializeField] private bool logSpawnFailures = false;
    [SerializeField] private bool drawGizmos = true;

    #endregion

    #region State

    private readonly List<EnemySpawnTracker> aliveEnemies = new List<EnemySpawnTracker>();
    private int[] aliveByType = new int[1]; // 0 = base
    private int[] typeWeights = new int[1];

    private float survivalTime;
    private float spawnTimer;
    private float logTimer;
    private bool isSpawning;
    private bool playerDead;
    private bool warnedMissingSetup;
    private bool warnedMissingStats;
    private float cosMaxSpawnSlope;

    private float nextHordeTime;
    private float hordeEndTime;
    private int lastHordeSecond = -1;

    public event Action OnHordeStarted;
    public event Action OnHordeEnded;

    #endregion

    #region Properties

    public bool IsHordeActive { get; private set; }
    public float SurvivalTime => survivalTime;
    public int AliveCount => aliveEnemies.Count;
    public bool IsSpawning => isSpawning && !playerDead;
    public int DifficultyMinutes => Mathf.FloorToInt(survivalTime / 60f);
    public int DifficultyLevel => DifficultyMinutes + 1;

    public float Difficulty
    {
        get => difficulty;
        set => difficulty = Mathf.Max(0f, value);
    }

    public float DifficultyFactor => 1f + Mathf.Max(0f, difficulty) / 100f;

    public int CurrentHealthMultiplier => Mathf.Min(healthMultiplierCap, startHealthMultiplier + Steps(healthStepMinutes));
    public int CurrentHealthBonus => Mathf.Min(extraHealthCap, extraHealthPerMinute * DifficultyMinutes);
    public int CurrentDamageMultiplier => Mathf.Min(damageMultiplierCap, startDamageMultiplier + Steps(damageMultiplierEveryMinutes));
    public int CurrentDamageBonus => Mathf.Min(extraDamageCap, extraDamagePerMinute * DifficultyMinutes);

    private float Ramp => Mathf.Clamp01(survivalTime / (rampMinutes * 60f));

    public int CurrentMaxAlive
    {
        get
        {
            float limit = Mathf.Min(aliveLimitCap, startAliveLimit + aliveLimitPerMinute * DifficultyMinutes) * DifficultyFactor;

            if (IsHordeActive)
                limit = Mathf.Max(limit, Mathf.Min(hordeAliveCap, limit * hordeAliveMultiplier));

            return Mathf.RoundToInt(limit);
        }
    }

    public int CurrentMinAlive
    {
        get
        {
            if (IsHordeActive) return CurrentMaxAlive / 2;

            int min = Mathf.Min(minAliveCap, startMinAlive + minAlivePerMinute * DifficultyMinutes);
            return Mathf.Min(min, CurrentMaxAlive);
        }
    }

    public float CurrentSpawnInterval
    {
        get
        {
            float interval = Mathf.Lerp(startInterval, endInterval, Ramp) / (DifficultyFactor * spawnRate);
            if (IsHordeActive) interval /= hordeSpawnRateMultiplier;
            return Mathf.Max(0.1f, interval);
        }
    }

    public void SetDifficulty(float percent) => Difficulty = percent;

    #endregion

    #region Unity

    private void Start()
    {
        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) player = playerObj.transform;
        }

        if (playerCamera == null) playerCamera = Camera.main;

        cosMaxSpawnSlope = Mathf.Cos(maxSpawnSlope * Mathf.Deg2Rad);

        EnsureTypeArrays();
        PrintEnemyTypes();
        ScheduleHorde();
        HideHordeText();

        spawnTimer = initialDelay;
        isSpawning = spawnOnStart;
    }

    private void Update()
    {
        if (!isSpawning || playerDead || !HasValidSetup()) return;

        float delta = Time.deltaTime;
        if (delta <= 0f) return;

        survivalTime += delta;
        UpdateHorde();

        // Refill fast when the map feels empty
        if (survivalTime > initialDelay && aliveEnemies.Count < CurrentMinAlive)
            spawnTimer = Mathf.Min(spawnTimer, refillDelay);

        spawnTimer -= delta;
        if (spawnTimer <= 0f)
            spawnTimer = SpawnTick();

        if (logEnabled)
        {
            logTimer -= delta;
            if (logTimer <= 0f)
            {
                logTimer = logInterval;
                LogStatus();
            }
        }
    }

    private void OnValidate()
    {
        if (maxSpawnRadius < minSpawnRadius) maxSpawnRadius = minSpawnRadius;
        if (endInterval > startInterval) endInterval = startInterval;
        if (aliveLimitCap < startAliveLimit) aliveLimitCap = startAliveLimit;
        if (hordeEveryMinutes.x < 0.1f) hordeEveryMinutes.x = 0.1f;
        if (hordeEveryMinutes.y < hordeEveryMinutes.x) hordeEveryMinutes.y = hordeEveryMinutes.x;
        if (healthMultiplierCap < startHealthMultiplier) healthMultiplierCap = startHealthMultiplier;
        if (damageMultiplierCap < startDamageMultiplier) damageMultiplierCap = startDamageMultiplier;

        startGroup.x = Mathf.Max(1, startGroup.x);
        startGroup.y = Mathf.Max(startGroup.x, startGroup.y);
        endGroup.x = Mathf.Max(1, endGroup.x);
        endGroup.y = Mathf.Max(endGroup.x, endGroup.y);

        if (extraEnemyTypes == null) return;

        foreach (ExtraEnemyType t in extraEnemyTypes)
        {
            if (t == null) continue;
            if (t.weightCap < t.startWeight) t.weightCap = t.startWeight;
            if (t.maxAliveCap > 0 && t.maxAliveCap < t.maxAliveAtUnlock) t.maxAliveCap = t.maxAliveAtUnlock;
        }
    }

    #endregion

    #region Public API

    public void StartSpawning() => isSpawning = true;

    public void StopSpawning() => isSpawning = false;

    public void NotifyPlayerDied()
    {
        playerDead = true;
        isSpawning = false;
        HideHordeText();

        if (logEnabled)
            Debug.Log($"[EnemySpawner] Player died. Survived {FormatTime(survivalTime)}.");
    }

    public void UnlockEnemyType(string typeName)
    {
        bool found = false;

        foreach (ExtraEnemyType t in extraEnemyTypes)
        {
            if (t == null || t.typeName != typeName) continue;
            t.forceUnlocked = true;
            found = true;
        }

        if (!found)
            Debug.LogWarning($"[EnemySpawner] No extra type named '{typeName}'.");
    }

    public int GetAliveCount(int typeIndex)
    {
        return typeIndex >= 0 && typeIndex < aliveByType.Length ? aliveByType[typeIndex] : 0;
    }

    public void Unregister(EnemySpawnTracker tracker)
    {
        if (!aliveEnemies.Remove(tracker)) return;

        int index = tracker.TypeIndex;
        if (index >= 0 && index < aliveByType.Length && aliveByType[index] > 0)
            aliveByType[index]--;
    }

    #endregion

    #region Horde

    private void UpdateHorde()
    {
        if (IsHordeActive)
        {
            if (survivalTime >= hordeEndTime) EndHorde();
            else ShowHordeText("HORDE", hordeEndTime - survivalTime);
            return;
        }

        if (!hordeEnabled) return;

        float timeLeft = nextHordeTime - survivalTime;

        if (timeLeft <= 0f) StartHorde();
        else if (timeLeft <= hordeWarningTime) ShowHordeText("HORDE INCOMING", timeLeft);
    }

    private void StartHorde()
    {
        IsHordeActive = true;
        hordeEndTime = survivalTime + hordeDuration;
        lastHordeSecond = -1;
        spawnTimer = 0f;

        if (hordeSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySound(SoundCategory.SFX, hordeSound, hordeSoundVolume, 0f, 1f);

        OnHordeStarted?.Invoke();
        if (logEnabled) Debug.Log("[EnemySpawner] HORDE started.");
    }

    private void EndHorde()
    {
        IsHordeActive = false;
        ScheduleHorde();
        HideHordeText();
        spawnTimer = CurrentSpawnInterval;

        OnHordeEnded?.Invoke();
        if (logEnabled) Debug.Log("[EnemySpawner] HORDE ended.");
    }

    private void ScheduleHorde()
    {
        nextHordeTime = survivalTime + Random.Range(hordeEveryMinutes.x, hordeEveryMinutes.y) * 60f;
    }

    private void ShowHordeText(string label, float time)
    {
        if (hordeText == null) return;

        int seconds = Mathf.CeilToInt(time);
        if (hordeText.enabled && seconds == lastHordeSecond) return;

        lastHordeSecond = seconds;
        hordeText.enabled = true;
        hordeText.text = $"{label} {seconds}";
    }

    private void HideHordeText()
    {
        lastHordeSecond = -1;
        if (hordeText != null) hordeText.enabled = false;
    }

    #endregion

    #region Spawning

    private int Steps(int everyMinutes)
    {
        return everyMinutes > 0 ? DifficultyMinutes / everyMinutes : 0;
    }

    private bool HasValidSetup()
    {
        bool hasAnyPrefab = enemyPrefab != null || HasAnyExtraPrefab();
        bool hasPlayer = player != null && player.gameObject.activeInHierarchy;
        bool ok = hasAnyPrefab && hasPlayer;

        if (!ok && !warnedMissingSetup)
            Debug.LogWarning("[EnemySpawner] Missing enemy prefab or active player.");

        warnedMissingSetup = !ok;
        return ok;
    }

    private bool HasAnyExtraPrefab()
    {
        if (extraEnemyTypes == null) return false;

        foreach (ExtraEnemyType t in extraEnemyTypes)
            if (t != null && t.prefab != null) return true;

        return false;
    }

    private void EnsureTypeArrays()
    {
        int needed = (extraEnemyTypes != null ? extraEnemyTypes.Count : 0) + 1;
        if (aliveByType.Length == needed) return;

        aliveByType = new int[needed];
        typeWeights = new int[needed];
        RecountAlive();
    }

    private void RecountAlive()
    {
        Array.Clear(aliveByType, 0, aliveByType.Length);

        foreach (EnemySpawnTracker t in aliveEnemies)
        {
            if (t != null && t.TypeIndex >= 0 && t.TypeIndex < aliveByType.Length)
                aliveByType[t.TypeIndex]++;
        }
    }

    private float SpawnTick()
    {
        int removed = aliveEnemies.RemoveAll(e => e == null);
        EnsureTypeArrays();
        if (removed > 0) RecountAlive();

        int freeSlots = CurrentMaxAlive - aliveEnemies.Count;
        if (freeSlots <= 0) return CurrentSpawnInterval;

        int spawned = SpawnGroup(Mathf.Min(GetRandomGroupSize(), freeSlots));
        if (spawned > 0) return CurrentSpawnInterval;

        if (logSpawnFailures)
            Debug.LogWarning("[EnemySpawner] Group failed to spawn, retrying.");

        return retryDelayOnFail;
    }

    private int SpawnGroup(int count)
    {
        bool hasCenter = false;
        Vector3 center = Vector3.zero;

        // Hordes come from every direction
        if (spawnGroupsTogether && !IsHordeActive && count > 1)
            hasCenter = TryFindSpawnPosition(false, Vector3.zero, out center);

        int spawned = 0;

        for (int i = 0; i < count; i++)
        {
            int typeIndex = ChooseEnemyType();
            if (typeIndex < 0) break;

            bool found = false;
            Vector3 position = Vector3.zero;

            if (hasCenter)
                found = TryFindSpawnPosition(true, center, out position);

            if (!found)
                found = TryFindSpawnPosition(false, Vector3.zero, out position);

            if (found && CreateEnemy(typeIndex, position))
                spawned++;
        }

        return spawned;
    }

    private int ChooseEnemyType()
    {
        int minutes = DifficultyMinutes;

        typeWeights[0] = enemyPrefab != null ? baseWeight : 0;
        int total = typeWeights[0];

        for (int i = 0; i < extraEnemyTypes.Count; i++)
        {
            ExtraEnemyType t = extraEnemyTypes[i];
            int weight = 0;

            if (t != null && t.prefab != null && IsTypeUnlocked(t, minutes) && aliveByType[i + 1] < GetTypeMaxAlive(t, minutes))
                weight = GetTypeWeight(t, minutes);

            typeWeights[i + 1] = weight;
            total += weight;
        }

        if (total <= 0) return -1;

        int roll = Random.Range(0, total);

        for (int i = 0; i < typeWeights.Length; i++)
        {
            if (roll < typeWeights[i]) return i;
            roll -= typeWeights[i];
        }

        return -1;
    }

    private static bool IsTypeUnlocked(ExtraEnemyType t, int minutes)
    {
        return t.forceUnlocked || minutes >= t.unlockAtDifficultyMinute;
    }

    private static int GetTypeWeight(ExtraEnemyType t, int minutes)
    {
        int since = Mathf.Max(0, minutes - t.unlockAtDifficultyMinute);
        return Mathf.Min(t.weightCap, t.startWeight + t.weightPerMinute * since);
    }

    private int GetTypeMaxAlive(ExtraEnemyType t, int minutes)
    {
        if (t.maxAliveCap <= 0) return int.MaxValue;

        int since = Mathf.Max(0, minutes - t.unlockAtDifficultyMinute);
        float value = Mathf.Min(t.maxAliveCap, t.maxAliveAtUnlock + t.extraAlivePerMinute * since) * DifficultyFactor;
        if (IsHordeActive) value *= hordeAliveMultiplier;

        return Mathf.RoundToInt(value);
    }

    private int GetRandomGroupSize()
    {
        int min = Mathf.RoundToInt(Mathf.Lerp(startGroup.x, endGroup.x, Ramp));
        int max = Mathf.RoundToInt(Mathf.Lerp(startGroup.y, endGroup.y, Ramp));

        float factor = DifficultyFactor * (IsHordeActive ? hordeGroupMultiplier : 1f);
        int size = RandomRound(Random.Range(min, max + 1) * factor);

        return Mathf.Clamp(size, 1, groupSizeCap);
    }

    private static int RandomRound(float value)
    {
        int floor = Mathf.FloorToInt(value);
        return floor + (Random.value < value - floor ? 1 : 0);
    }

    #endregion

    #region Positioning

    private bool TryFindSpawnPosition(bool aroundCenter, Vector3 center, out Vector3 result)
    {
        Vector3 playerPos = player.position;
        float minSqr = minSpawnRadius * minSpawnRadius;
        float maxSqr = maxSpawnRadius * maxSpawnRadius;

        for (int attempt = 0; attempt < maxAttemptsPerEnemy; attempt++)
        {
            Vector3 candidate;

            if (aroundCenter)
            {
                Vector2 offset = Random.insideUnitCircle * groupSpreadRadius;
                candidate = center + new Vector3(offset.x, 0f, offset.y);
            }
            else
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float distance = Mathf.Sqrt(Random.Range(minSqr, maxSqr));
                candidate = playerPos + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            }

            if (!TryGetGround(candidate, playerPos.y, out Vector3 groundPoint))
                continue;

            if (!IsValidSpawnPoint(groundPoint, playerPos, attempt >= relaxViewCheckAfterAttempts))
                continue;

            result = groundPoint;
            return true;
        }

        result = Vector3.zero;
        return false;
    }

    private bool TryGetGround(Vector3 point, float referenceY, out Vector3 groundPoint)
    {
        Vector3 origin = new Vector3(point.x, referenceY + groundRaycastHeight, point.z);

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundRaycastHeight * 2f, groundMask, QueryTriggerInteraction.Ignore)
            && hit.normal.y >= cosMaxSpawnSlope
            && hit.collider.GetComponentInParent<EnemySpawnTracker>() == null
            && !hit.collider.transform.IsChildOf(player))
        {
            groundPoint = hit.point;
            return true;
        }

        groundPoint = Vector3.zero;
        return false;
    }

    private bool IsValidSpawnPoint(Vector3 point, Vector3 playerPos, bool ignoreView)
    {
        Vector3 toPoint = point - playerPos;
        float verticalDiff = Mathf.Abs(toPoint.y);
        toPoint.y = 0f;

        if (toPoint.sqrMagnitude < minSpawnRadius * minSpawnRadius) return false;
        if (verticalDiff > maxHeightDifference) return false;

        float spacingSqr = minEnemySpacing * minEnemySpacing;

        for (int i = 0; i < aliveEnemies.Count; i++)
        {
            EnemySpawnTracker other = aliveEnemies[i];
            if (other != null && (other.transform.position - point).sqrMagnitude < spacingSqr) return false;
        }

        if (obstacleMask.value != 0)
        {
            Vector3 bottom = point + Vector3.up * (enemyClearanceRadius + 0.05f);
            Vector3 top = point + Vector3.up * Mathf.Max(enemyClearanceHeight - enemyClearanceRadius, enemyClearanceRadius + 0.05f);

            if (Physics.CheckCapsule(bottom, top, enemyClearanceRadius, obstacleMask, QueryTriggerInteraction.Ignore))
                return false;
        }

        return !(avoidCameraView && !ignoreView && IsInCameraView(point));
    }

    private bool IsInCameraView(Vector3 point)
    {
        if (playerCamera == null) return false;

        Transform cam = playerCamera.transform;
        Vector3 target = point + Vector3.up;

        Vector3 flatForward = cam.forward;
        flatForward.y = 0f;
        Vector3 flatToTarget = target - cam.position;
        flatToTarget.y = 0f;

        if (flatForward.sqrMagnitude < 0.0001f || flatToTarget.sqrMagnitude < 0.0001f) return false;
        if (Vector3.Angle(flatForward, flatToTarget) > viewAvoidHalfAngle) return false;
        if (!allowIfOccluded) return true;

        return !Physics.Linecast(cam.position, target, lineOfSightMask, QueryTriggerInteraction.Ignore);
    }

    #endregion

    #region Creation

    private bool CreateEnemy(int typeIndex, Vector3 position)
    {
        GameObject prefab = typeIndex == 0
            ? (enemyPrefab != null ? enemyPrefab.gameObject : null)
            : extraEnemyTypes[typeIndex - 1].prefab;

        if (prefab == null) return false;

        Vector3 lookDir = player.position - position;
        lookDir.y = 0f;
        Quaternion rotation = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir) : Quaternion.identity;

        GameObject instance = Instantiate(prefab, position, rotation, enemyContainer);

        EnemyAI groundEnemy = instance.GetComponent<EnemyAI>();
        if (groundEnemy != null)
            groundEnemy.PlaceFeetAt(position);

        // NavMesh enemies (flying)
        NavMeshAgent agent = instance.GetComponent<NavMeshAgent>();
        if (agent != null && agent.enabled && NavMesh.SamplePosition(position, out NavMeshHit navHit, 3f, NavMesh.AllAreas))
            agent.Warp(navHit.position);

        ApplyStats(instance, prefab.name);

        EnemySpawnTracker tracker = instance.AddComponent<EnemySpawnTracker>();
        tracker.Setup(this, typeIndex);
        aliveEnemies.Add(tracker);
        aliveByType[typeIndex]++;

        return true;
    }

    private void ApplyStats(GameObject instance, string prefabName)
    {
        float factor = DifficultyFactor;
        IEnemyDifficultyScaling precise = instance.GetComponent<IEnemyDifficultyScaling>();
        IEnemyStats stats = instance.GetComponent<IEnemyStats>();

        if (stats != null)
        {
            int hMult = CurrentHealthMultiplier;
            int hBonus = CurrentHealthBonus;
            int dMult = CurrentDamageMultiplier;
            int dBonus = CurrentDamageBonus;

            if (precise == null && factor > 1f)
            {
                hMult = Mathf.Max(1, Mathf.RoundToInt(hMult * factor));
                hBonus = Mathf.RoundToInt(hBonus * factor);
                dMult = Mathf.Max(1, Mathf.RoundToInt(dMult * factor));
                dBonus = Mathf.RoundToInt(dBonus * factor);
            }

            stats.ApplyScaling(hMult, hBonus, dMult, dBonus);
        }
        else if (!warnedMissingStats)
        {
            warnedMissingStats = true;
            Debug.LogWarning($"[EnemySpawner] '{prefabName}' has no IEnemyStats, spawning unscaled.");
        }

        if (precise != null && factor > 1f)
            precise.ApplyDifficultyFactor(factor, factor);
    }

    #endregion

    #region Debug

    [ContextMenu("Start Horde Now")]
    private void DebugStartHorde()
    {
        if (Application.isPlaying && !IsHordeActive) StartHorde();
    }

    [ContextMenu("Skip 1 Minute")]
    private void DebugSkipMinute()
    {
        if (Application.isPlaying) survivalTime += 60f;
    }

    [ContextMenu("Print Enemy Types")]
    private void PrintEnemyTypes()
    {
        foreach (ExtraEnemyType t in extraEnemyTypes)
        {
            if (t == null) continue;

            Debug.Log($"[EnemySpawner] '{t.typeName}': unlock minute {t.unlockAtDifficultyMinute}, weight {t.startWeight}, " +
                      $"max alive {t.maxAliveAtUnlock}, prefab {(t.prefab != null ? t.prefab.name : "NONE")}");

            if (t.prefab == null)
                Debug.LogWarning($"[EnemySpawner] '{t.typeName}' has no prefab, it will never spawn.");
            if (t.startWeight <= 0 && t.weightPerMinute <= 0)
                Debug.LogWarning($"[EnemySpawner] '{t.typeName}' has weight 0, it will never spawn.");
            if (t.maxAliveCap > 0 && t.maxAliveAtUnlock <= 0 && t.extraAlivePerMinute <= 0)
                Debug.LogWarning($"[EnemySpawner] '{t.typeName}' has max alive 0, it will never spawn.");
        }
    }

    private void LogStatus()
    {
        int minutes = DifficultyMinutes;
        string types = $"Base {GetAliveCount(0)}";

        for (int i = 0; i < extraEnemyTypes.Count; i++)
        {
            ExtraEnemyType t = extraEnemyTypes[i];
            if (t == null) continue;

            string state = IsTypeUnlocked(t, minutes)
                ? $"weight {GetTypeWeight(t, minutes)}"
                : $"locked until min {t.unlockAtDifficultyMinute}";

            types += $", {t.typeName} {GetAliveCount(i + 1)} ({state})";
        }

        Debug.Log($"[EnemySpawner] {FormatTime(survivalTime)}{(IsHordeActive ? " HORDE" : "")} | " +
                  $"Alive {aliveEnemies.Count}/{CurrentMaxAlive} [{types}] | Interval {CurrentSpawnInterval:F2}s | " +
                  $"HP x{CurrentHealthMultiplier} (+{CurrentHealthBonus}) | Next horde {FormatTime(nextHordeTime)}");
    }

    private static string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        return $"{total / 60:00}:{total % 60:00}";
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;

        Vector3 center = player != null ? player.position : transform.position;

        Gizmos.color = Color.red;
        DrawCircle(center, minSpawnRadius);
        Gizmos.color = Color.green;
        DrawCircle(center, maxSpawnRadius);
    }

    private static void DrawCircle(Vector3 center, float radius, int segments = 48)
    {
        Vector3 prev = center + new Vector3(radius, 0f, 0f);

        for (int i = 1; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 next = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }

    #endregion
}
