using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(-2000)]
public class UpgradeSelectionMenu : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private PlayerUpgrades playerUpgrades;
    [SerializeField] private UpgradeCatalog catalog;
    [SerializeField] private UpgradesMenu upgradesMenu;
    [SerializeField] private PlayerXP playerXP;

    [Header("Opciones")]
    [SerializeField, Range(1, 6)] private int optionCount = 3;

    [Header("Recursos")]
    [SerializeField] private int banishCharges = -1;
    [SerializeField] private int refreshCharges = -1;

    [Header("Proteccion contra clicks accidentales")]
    [SerializeField, Min(0f)] private float inputLockSeconds = 0.3f;
    [SerializeField, Min(0f)] private float refreshLockSeconds = 0.15f;

    [Header("Teclado")]
    [SerializeField] private bool useKeyboardInput = true;
    [SerializeField] private KeyCode[] previousKeys = { KeyCode.LeftArrow, KeyCode.UpArrow };
    [SerializeField] private KeyCode[] nextKeys = { KeyCode.RightArrow, KeyCode.DownArrow };
    [SerializeField] private KeyCode[] confirmKeys = { KeyCode.Return, KeyCode.KeypadEnter };

    public event Action MenuOpened;
    public event Action MenuClosed;
    public event Action OptionsChanged;
    public event Action<int> SelectionChanged;
    public event Action<bool> BanishModeChanged;
    public event Action<UpgradeOption> OptionChosen;
    public event Action<UpgradeOption> OptionBanished;
    public event Action NoOptionsAvailable;
    public event Action ChargesChanged;
    public event Action<bool> InputLockChanged;

    private readonly List<UpgradeOption> options = new List<UpgradeOption>(6);
    private UpgradeOptionGenerator generator;

    private int selectedIndex = -1;
    private int pendingSelections;
    private bool banishMode;
    private bool isResolving;

    private float inputUnlockTime;                                
    private float lastMouseDownTime = float.NegativeInfinity;    
    private int lastActionFrame = -1;                         
    private bool lockAnnounced = true;

    public bool IsOpen { get; private set; }
    public bool BanishMode => banishMode;
    public IReadOnlyList<UpgradeOption> Options => options;
    public int SelectedIndex => selectedIndex;
    public UpgradeOption SelectedOption => selectedIndex >= 0 && selectedIndex < options.Count ? options[selectedIndex] : null;
    public int PendingSelections => pendingSelections;
    public int BanishesLeft => banishCharges;
    public int RefreshesLeft => refreshCharges;
    public bool CanBanish => IsOpen && banishCharges != 0;
    public bool CanRefresh => IsOpen && refreshCharges != 0 && generator != null;
    public bool IsInputLocked => IsOpen && Time.unscaledTime < inputUnlockTime;

    private void Awake()
    {
        if (playerUpgrades == null || catalog == null)
        {
            Debug.LogError("[UpgradeSelectionMenu] Faltan referencias (PlayerUpgrades y/o UpgradeCatalog).", this);
            enabled = false;
            return;
        }

        catalog.Rebuild();
        generator = new UpgradeOptionGenerator(catalog, playerUpgrades);
    }

    private void OnEnable()
    {
        if (playerXP != null) playerXP.OnLevelUp += HandleLevelUp;
    }

    private void OnDisable()
    {
        if (playerXP != null) playerXP.OnLevelUp -= HandleLevelUp;
    }

    private void HandleLevelUp(int newLevel)
    {
        RequestSelection();
    }

    private void Update()
    {
        if (!IsOpen) return;

        if (Input.GetMouseButtonDown(0))
            lastMouseDownTime = Time.unscaledTime;

        if (!lockAnnounced && Time.unscaledTime >= inputUnlockTime)
        {
            lockAnnounced = true;
            InputLockChanged?.Invoke(false);
        }

        if (!useKeyboardInput || isResolving) return;

        if (AnyKeyDown(previousKeys)) MoveSelection(-1);
        else if (AnyKeyDown(nextKeys)) MoveSelection(1);

        if (AnyKeyDown(confirmKeys)) ConfirmSelected();
    }

    private static bool AnyKeyDown(KeyCode[] keys)
    {
        if (keys == null) return false;
        for (int i = 0; i < keys.Length; i++)
        {
            if (Input.GetKeyDown(keys[i])) return true;
        }
        return false;
    }

    #region Proteccion de input

    private void BeginInputLock(float seconds)
    {
        inputUnlockTime = Time.unscaledTime + seconds;
        lastMouseDownTime = float.NegativeInfinity;

        if (seconds > 0f)
        {
            lockAnnounced = false;
            InputLockChanged?.Invoke(true);
        }
        else
        {
            lockAnnounced = true;
        }
    }

    private bool AcceptsAction()
    {
        if (Time.unscaledTime < inputUnlockTime) return false; //bloqueo temporal

        if (Input.GetMouseButtonUp(0) && lastMouseDownTime < inputUnlockTime) return false;

        return true;
    }

    private bool TryBeginAction()
    {
        if (!AcceptsAction()) return false;
        if (lastActionFrame == Time.frameCount) return false;

        lastActionFrame = Time.frameCount;
        return true;
    }

    private static void ClearUiSelection()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null && eventSystem.currentSelectedGameObject != null)
            eventSystem.SetSelectedGameObject(null);
    }

    #endregion

    #region Abrir

    public void RequestSelection()
    {
        if (generator == null) return;

        pendingSelections++;
        if (!IsOpen) OpenNext();
    }

    private void OpenNext()
    {
        RollOptions();

        if (options.Count == 0)
        {
            pendingSelections = 0;
            NoOptionsAvailable?.Invoke();
            return;
        }

        IsOpen = true;
        BeginInputLock(inputLockSeconds);
        ClearUiSelection();
        if (upgradesMenu != null) upgradesMenu.OpenMenu(); 

        MenuOpened?.Invoke();
        OptionsChanged?.Invoke();
        SelectionChanged?.Invoke(selectedIndex);
    }

    private void RollOptions()
    {
        for (int i = 0; i < options.Count; i++)
            options[i].Resolve();

        generator.Generate(optionCount, options);
        selectedIndex = options.Count > 0 ? 0 : -1;
    }

    #endregion

    #region Seleccion

   
    public void SetSelectedIndex(int index)
    {
        if (!IsOpen || index < 0 || index >= options.Count || index == selectedIndex) return;

        selectedIndex = index;
        SelectionChanged?.Invoke(selectedIndex);
    }

    
    public void MoveSelection(int direction)
    {
        if (!IsOpen || options.Count == 0) return;

        int next = (selectedIndex + direction) % options.Count;
        if (next < 0) next += options.Count;
        SetSelectedIndex(next);
    }

  
    public void ConfirmSelected()
    {
        ChooseOption(selectedIndex);
    }

   
    public void ChooseOption(int index)
    {
        if (!IsOpen || isResolving || index < 0 || index >= options.Count) return;

        UpgradeOption option = options[index];
        if (option.IsResolved) return;
        if (!TryBeginAction()) return;

        isResolving = true;
        try
        {
            if (banishMode) BanishOption(option);
            else ApplyOption(option);
        }
        finally
        {
            isResolving = false;
        }
    }

    private void ApplyOption(UpgradeOption option)
    {       
        if (!playerUpgrades.TryApply(option))
        {
           
            RollOptions();

            if (options.Count == 0)
            {
                CloseMenu();
                return;
            }

            BeginInputLock(refreshLockSeconds); 
            OptionsChanged?.Invoke();
            SelectionChanged?.Invoke(selectedIndex);
            return;
        }

        option.Resolve();
        OptionChosen?.Invoke(option);
        CloseMenu();
    }

    private void BanishOption(UpgradeOption option)
    {
        if (!CanBanish)
        {
            SetBanishModeInternal(false);
            return;
        }
              
        playerUpgrades.BanOption(option);
        if (banishCharges > 0) banishCharges--;

        option.Resolve();
        OptionBanished?.Invoke(option);
        ChargesChanged?.Invoke();
        CloseMenu();
    }

    #endregion

    #region Skip / Refresh / Banish

   
    public void Skip()
    {
        if (!IsOpen || isResolving || !TryBeginAction()) return;
        CloseMenu();
    }

    public void Refresh()
    {
        if (!IsOpen || isResolving || !CanRefresh || !TryBeginAction()) return;

        RollOptions();
        if (refreshCharges > 0) refreshCharges--;
        ClearUiSelection();

        if (options.Count == 0)
        {
            CloseMenu();
            return;
        }

        BeginInputLock(refreshLockSeconds);
        ChargesChanged?.Invoke();
        OptionsChanged?.Invoke();
        SelectionChanged?.Invoke(selectedIndex);
    }

    public void ToggleBanishMode()
    {
        SetBanishMode(!banishMode);
    }

    public void SetBanishMode(bool active)
    {
        if (!IsOpen || isResolving) return;
        if (active && !CanBanish) return;
        if (!TryBeginAction()) return;

        SetBanishModeInternal(active);
        ClearUiSelection();
    }

    private void SetBanishModeInternal(bool active)
    {
        if (banishMode == active) return;

        banishMode = active;
        BanishModeChanged?.Invoke(active);
    }

   
    public void AddBanishCharges(int amount)
    {
        if (banishCharges < 0 || amount == 0) return;
        banishCharges = Mathf.Max(0, banishCharges + amount);
        ChargesChanged?.Invoke();
    }

    public void AddRefreshCharges(int amount)
    {
        if (refreshCharges < 0 || amount == 0) return;
        refreshCharges = Mathf.Max(0, refreshCharges + amount);
        ChargesChanged?.Invoke();
    }

    #endregion

    #region Cerrar

    private void CloseMenu()
    {
        IsOpen = false;

        for (int i = 0; i < options.Count; i++)
            options[i].Resolve(); 

        SetBanishModeInternal(false);
        if (upgradesMenu != null) upgradesMenu.CloseMenu();
        ClearUiSelection();

        pendingSelections = Mathf.Max(0, pendingSelections - 1);
        MenuClosed?.Invoke();

        if (pendingSelections > 0) OpenNext(); 
    }

    #endregion
}
