using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum PickupType
{
    XP,
    Gold
}

public abstract class CollectiblePickup : MonoBehaviour
{
    #region Fields

    public static readonly List<CollectiblePickup> Active = new List<CollectiblePickup>();

    [Header("Value")]
    [FormerlySerializedAs("Value")]
    [SerializeField] protected int value = 1;
    [Min(0)][SerializeField] private int valueVariation = 5;

    [Header("Fall")]
    [SerializeField] private bool fallToGround = true;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float fallSpeed = 5f;

    [System.NonSerialized] public bool isAttracted;
    [System.NonSerialized] public bool isCollected;
    [System.NonSerialized] public float extraSpeed;

    private const float HoverHeight = 0.2f;
    private const float GroundRecheckInterval = 0.25f;

    private int rolledValue;
    private int registryIndex = -1;
    private bool grounded;
    private float groundedRecheckTimer;

    public int Value => rolledValue > 0 ? rolledValue : Mathf.Max(1, value);
    public abstract PickupType Type { get; }

    #endregion

    #region Unity

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Active.Clear();
    }

    protected virtual void OnEnable()
    {
        isAttracted = false;
        isCollected = false;
        grounded = false;
        extraSpeed = 0f;

        RollValue();

        registryIndex = Active.Count;
        Active.Add(this);
    }

    protected virtual void OnDisable()
    {
        // O(1) swap remove
        int last = Active.Count - 1;

        if (registryIndex >= 0 && registryIndex <= last)
        {
            CollectiblePickup moved = Active[last];
            Active[registryIndex] = moved;
            moved.registryIndex = registryIndex;
            Active.RemoveAt(last);
        }

        registryIndex = -1;
    }

    protected virtual void Update()
    {
        if (!fallToGround || isAttracted) return;

        if (grounded)
        {
            groundedRecheckTimer -= Time.deltaTime;
            if (groundedRecheckTimer > 0f) return;

            groundedRecheckTimer = GroundRecheckInterval;
            if (Physics.Raycast(transform.position, Vector3.down, HoverHeight + 0.05f, groundLayer, QueryTriggerInteraction.Ignore))
                return;

            grounded = false;
        }

        float step = fallSpeed * Time.deltaTime;

        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, HoverHeight + step, groundLayer, QueryTriggerInteraction.Ignore))
        {
            float free = hit.distance - HoverHeight;
            if (free > 0f)
                transform.position += Vector3.down * free;

            grounded = true;
            groundedRecheckTimer = Random.value * GroundRecheckInterval; // spread raycasts
            return;
        }

        transform.position += Vector3.down * step;
    }

    #endregion

    #region Helpers

    private void RollValue()
    {
        int min = Mathf.Max(1, value - valueVariation);
        int max = Mathf.Max(min, value + valueVariation);
        rolledValue = Random.Range(min, max + 1);
    }

    #endregion
}
