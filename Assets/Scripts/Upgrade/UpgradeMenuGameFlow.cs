using UnityEngine;

public class UpgradeMenuGameFlow : MonoBehaviour
{
    [SerializeField] private UpgradeSelectionMenu menu;

    [Header("Mientras el menu esta abierto")]
    [SerializeField] private bool pauseGame = true;
    [SerializeField] private bool showCursor = true;

    [Header("Input de combate")]
    [Tooltip("Se apaga mientras el menu esta abierto. Si lo dejas vacio se busca solo en la escena.")]
    [SerializeField] private WeaponController weaponController;
    [Tooltip("Al cerrar el menu, el arma espera a que sueltes el click izquierdo antes de volver a funcionar.")]
    [SerializeField] private bool waitForFireRelease = true;

    [Header("Otros scripts a apagar mientras esta abierto")]
    [Tooltip("Por ejemplo el script que mueve la camara con el mouse. Se prenden otra vez en cuanto se cierra el menu.")]
    [SerializeField] private Behaviour[] disableWhileOpen;

    private bool applied;
    private float previousTimeScale = 1f;
    private CursorLockMode previousLockState;
    private bool previousCursorVisible;
    private bool[] wasEnabled;

    private bool weaponWasEnabled;
    private bool weaponRearmPending; //el arma sigue apagada esperando que se suelte el click

    private void Awake()
    {
        if (weaponController == null) weaponController = FindObjectOfType<WeaponController>();
        wasEnabled = new bool[disableWhileOpen != null ? disableWhileOpen.Length : 0];
    }

    private void OnEnable()
    {
        if (menu == null) return;
        menu.MenuOpened += HandleOpened;
        menu.MenuClosed += HandleClosed;
    }

    private void OnDisable()
    {
        if (menu != null)
        {
            menu.MenuOpened -= HandleOpened;
            menu.MenuClosed -= HandleClosed;
        }

        Restore(false);      
        RearmWeapon();
    }

    private void Update()
    {
        if (weaponRearmPending && !Input.GetMouseButton(0))
            RearmWeapon();
    }

    private void HandleOpened()
    {
        if (weaponController != null)
        {
            if (!weaponRearmPending) weaponWasEnabled = weaponController.enabled; 
            weaponRearmPending = false;
            weaponController.enabled = false;
        }

        if (applied) return;
        applied = true;

        if (pauseGame)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        if (showCursor)
        {
            previousLockState = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        for (int i = 0; i < wasEnabled.Length; i++)
        {
            if (disableWhileOpen[i] == null || disableWhileOpen[i] == weaponController) continue;
            wasEnabled[i] = disableWhileOpen[i].enabled;
            disableWhileOpen[i].enabled = false;
        }
    }

    private void HandleClosed()
    {
        Restore(true);
    }

    private void Restore(bool allowDeferredWeapon)
    {
        if (applied)
        {
            applied = false;

            if (pauseGame) Time.timeScale = previousTimeScale;

            if (showCursor)
            {
                Cursor.lockState = previousLockState;
                Cursor.visible = previousCursorVisible;
            }

            for (int i = 0; i < wasEnabled.Length; i++)
            {
                if (disableWhileOpen[i] == null || disableWhileOpen[i] == weaponController) continue;
                disableWhileOpen[i].enabled = wasEnabled[i];
            }
        }

        if (weaponController == null || weaponController.enabled || !weaponWasEnabled) return;

        if (allowDeferredWeapon && waitForFireRelease && Input.GetMouseButton(0))
            weaponRearmPending = true;
        else
            RearmWeapon();
    }

    private void RearmWeapon()
    {
        weaponRearmPending = false;

        if (weaponController != null && weaponWasEnabled)
            weaponController.enabled = true;
    }
}
