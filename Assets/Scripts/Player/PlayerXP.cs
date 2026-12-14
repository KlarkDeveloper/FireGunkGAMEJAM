using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerXP : MonoBehaviour
{
    #region Inspector

    public int currentXP = 0;
    public int XPneededForNextLevel = 60;
    public int currentLevel = 1;
    public int currentGold = 0;

    [Header("Level Curve")]
    [Min(1)][SerializeField] private int levelOneXP = 60;
    [Min(0)][SerializeField] private int xpPerLevel = 10;
    [Min(1f)][SerializeField] private float xpLevelMultiplier = 1.08f;

    [Header("Pickup")]
    [Min(0f)] public float pickRange = 5f;
    [Min(0f)] public float attractionSpeed = 14f;
    [Min(0f)][SerializeField] private float attractionAcceleration = 40f;
    [Min(0.01f)] public float collectionDistance = 0.6f;
    [SerializeField] private Transform pickupTarget;

    [Header("Gains")]
    public float XP_Gain = 0f; // percent: 29 = x1.29
    [Min(0f)] public float XP_GainScale = 1f; // 2 = double effect
    public float Gold_Gain = 1f; // 1 = normal
    [Min(0f)][SerializeField] private float baseXPBoost = 1.05f;

    [Header("Time Bonus")]
    [Min(0f)][SerializeField] private float xpBonusPercentPerMinute = 1.3f;
    [Min(0f)][SerializeField] private float xpBonusMaxPercent = 4f;
    [Min(0f)][SerializeField] private float goldBonusPercentPerMinute = 5f;
    [Min(0f)][SerializeField] private float goldBonusMaxPercent = 100f;

    [Header("Horde")]
    [SerializeField] private EnemySpawner spawner;
    [Min(1f)][SerializeField] private float hordeXPMultiplier = 1.2f;
    [SerializeField] private bool magnetAfterHorde = true;

    [Header("UI")]
    [SerializeField] private Image xpBar;
    [SerializeField] private TMP_Text xpText;
    [SerializeField] private TMP_Text goldText;
    [SerializeField] private UpgradesMenu upgradeMenu;

    [Header("Sound")]
    [SerializeField] private AudioClip xpPickupSound;
    [Range(0f, 1f)][SerializeField] private float xpPickupVolume = 0.6f;
    [Range(0.5f, 2f)][SerializeField] private float xpPickupStartPitch = 0.8f;
    [Range(0f, 0.2f)][SerializeField] private float pitchPerCombo = 0.03f;
    [Min(1)][SerializeField] private int comboStepsBeforeLoop = 10;
    [Min(0.05f)][SerializeField] private float comboWindow = 0.5f;
    [Range(0f, 0.2f)][SerializeField] private float xpPitchRandomness = 0.02f;

    #endregion

    #region State

    public event Action<int> OnLevelUp;
    public event Action<int> OnGoldChanged;

    private const float MinSoundGap = 0.04f;

    private int previousXP;
    private float playTime;
    private float xpRemainder;
    private float goldRemainder;
    private int xpComboCount;
    private float timeSinceLastXPSound = Mathf.Infinity;

    public float TimeBonusFactor => TimeFactor(xpBonusPercentPerMinute, xpBonusMaxPercent);

    public float XPGainMultiplier => 1f + Mathf.Max(0f, XP_Gain) * XP_GainScale / 100f;

    public float CurrentXPMultiplier
    {
        get
        {
            float horde = spawner != null && spawner.IsHordeActive ? hordeXPMultiplier : 1f;
            return XPGainMultiplier * baseXPBoost * TimeBonusFactor * horde;
        }
    }

    public float CurrentGoldMultiplier =>
        Mathf.Max(0f, Gold_Gain) * TimeFactor(goldBonusPercentPerMinute, goldBonusMaxPercent);

    #endregion

    #region Unity

    private void Start()
    {
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null) spawner.OnHordeEnded += HandleHordeEnded;

        XPneededForNextLevel = RequiredXP(currentLevel);
        previousXP = currentXP;

        ProcessXP();
        UpdateXPUI();
        UpdateGoldUI();
    }

    private void OnDestroy()
    {
        if (spawner != null) spawner.OnHordeEnded -= HandleHordeEnded;
    }

    private void Update()
    {
        playTime += Time.deltaTime;
        timeSinceLastXPSound += Time.deltaTime;

        UpdatePickups();

        if (currentXP != previousXP)
        {
            ProcessXP();
            UpdateXPUI();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = (pickupTarget != null ? pickupTarget : transform).position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(center, pickRange);
    }

    #endregion

    #region Public API

    public void AddXP(int amount, bool applyMultipliers = true)
    {
        if (applyMultipliers && amount > 0)
            amount = ApplyGain(amount, CurrentXPMultiplier, ref xpRemainder);

        currentXP += amount;

        ProcessXP();
        UpdateXPUI();
    }

    public void AddGold(int amount, bool applyMultipliers = true)
    {
        if (applyMultipliers && amount > 0)
            amount = ApplyGain(amount, CurrentGoldMultiplier, ref goldRemainder);

        currentGold = Mathf.Max(0, currentGold + amount);

        UpdateGoldUI();
        OnGoldChanged?.Invoke(currentGold);
    }

    public bool TrySpendGold(int amount)
    {
        if (amount < 0 || currentGold < amount) return false;

        currentGold -= amount;

        UpdateGoldUI();
        OnGoldChanged?.Invoke(currentGold);
        return true;
    }

    public void AttractAllPickups()
    {
        foreach (CollectiblePickup pickup in CollectiblePickup.Active)
            pickup.isAttracted = true;
    }

    #endregion

    #region Pickups

    private void HandleHordeEnded()
    {
        if (magnetAfterHorde) AttractAllPickups();
    }

    private void UpdatePickups()
    {
        var pickups = CollectiblePickup.Active;
        if (pickups.Count == 0) return;

        Vector3 target = (pickupTarget != null ? pickupTarget : transform).position;
        float rangeSqr = pickRange * pickRange;
        float collectSqr = collectionDistance * collectionDistance;
        float delta = Time.deltaTime;

        for (int i = pickups.Count - 1; i >= 0; i--)
        {
            if (i >= pickups.Count) continue;

            CollectiblePickup pickup = pickups[i];
            if (pickup == null || pickup.isCollected) continue;

            Transform t = pickup.transform;

            if (!pickup.isAttracted)
            {
                if ((target - t.position).sqrMagnitude > rangeSqr) continue;
                pickup.isAttracted = true;
            }

            // Accelerates so it always catches the player
            pickup.extraSpeed += attractionAcceleration * delta;
            t.position = Vector3.MoveTowards(t.position, target, (attractionSpeed + pickup.extraSpeed) * delta);

            if ((target - t.position).sqrMagnitude <= collectSqr)
                Collect(pickup);
        }
    }

    private void Collect(CollectiblePickup pickup)
    {
        pickup.isCollected = true;
        PickupType type = pickup.Type;
        int amount = pickup.Value;

        Destroy(pickup.gameObject);

        switch (type)
        {
            case PickupType.XP:
                PlayXPPickupSound();
                AddXP(amount);
                break;
            case PickupType.Gold:
                AddGold(amount);
                break;
        }
    }

    #endregion

    #region Helpers

    private void PlayXPPickupSound()
    {
        if (xpPickupSound == null || SoundManager.Instance == null) return;
        if (timeSinceLastXPSound < MinSoundGap) return;

        xpComboCount = timeSinceLastXPSound > comboWindow ? 0 : xpComboCount + 1;
        timeSinceLastXPSound = 0f;

        float pitch = xpPickupStartPitch + (xpComboCount % comboStepsBeforeLoop) * pitchPerCombo;
        SoundManager.Instance.PlaySound(SoundCategory.SFX, xpPickupSound, xpPickupVolume, xpPitchRandomness, pitch);
    }

    private int RequiredXP(int level)
    {
        float linear = levelOneXP + xpPerLevel * (level - 1);
        float required = linear * Mathf.Pow(xpLevelMultiplier, level - 1);
        return Mathf.RoundToInt(Mathf.Min(required, 100000000f)); 
    }

    private float TimeFactor(float percentPerMinute, float maxPercent)
    {
        return 1f + Mathf.Min(maxPercent, percentPerMinute * playTime / 60f) / 100f;
    }

    private void ProcessXP()
    {
        currentXP = Mathf.Max(0, currentXP);

        while (currentXP >= XPneededForNextLevel)
        {
            currentXP -= XPneededForNextLevel;
            currentLevel++;
            XPneededForNextLevel = RequiredXP(currentLevel);

            OnLevelUp?.Invoke(currentLevel);
        }

        previousXP = currentXP;
    }

    private void UpdateXPUI()
    {
        if (xpBar != null)
            xpBar.fillAmount = (float)currentXP / XPneededForNextLevel;

        if (xpText != null)
            xpText.text = currentXP + " / " + XPneededForNextLevel;
    }

    private void UpdateGoldUI()
    {
        if (goldText != null)
            goldText.text = currentGold.ToString();
    }

    private static int ApplyGain(int baseAmount, float multiplier, ref float remainder)
    {
        float total = baseAmount * multiplier + remainder;
        int whole = Mathf.FloorToInt(total);
        remainder = total - whole;
        return whole;
    }

    #endregion
}
