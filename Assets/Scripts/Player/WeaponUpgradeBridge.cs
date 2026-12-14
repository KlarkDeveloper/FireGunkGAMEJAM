using System.Collections;
using UnityEngine;

public class WeaponUpgradeBridge : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private PlayerUpgrades playerUpgrades;
    [SerializeField] private WeaponController weaponController;
    [Tooltip("El mismo catalogo que usa UpgradeSelectionMenu. Sirve para encontrar la definicion del arma inicial.")]
    [SerializeField] private UpgradeCatalog catalog;

    [Header("Opcional")]
    [Tooltip("Normalmente vacio: el arma inicial se detecta sola. Asignalo solo si quieres forzar una definicion concreta " +
             "(en ese caso se equipa su WeaponData).")]
    [SerializeField] private WeaponDefinition startingWeapon;

    private void OnEnable()
    {
        if (playerUpgrades != null)
            playerUpgrades.UpgradeAcquired += HandleAcquired;
    }

    private void OnDisable()
    {
        if (playerUpgrades != null)
            playerUpgrades.UpgradeAcquired -= HandleAcquired;
    }

    private IEnumerator Start()
    {
        yield return null;
        RegisterStartingWeapon();
    }

    private void RegisterStartingWeapon()
    {
        if (playerUpgrades == null) return;

        WeaponDefinition definition = startingWeapon;

        if (definition == null && weaponController != null && catalog != null)
            definition = catalog.FindWeapon(weaponController.currentWeapon);

        if (definition == null)
        {
            string equipped = weaponController != null && weaponController.currentWeapon != null
                ? weaponController.currentWeapon.name
                : "(ninguna)";
            Debug.LogWarning("[WeaponUpgradeBridge] El arma equipada " + equipped + " no tiene WeaponDefinition en el catalogo. " +
                             "No se podra mejorar hasta que crees su WeaponDefinition (con ese WeaponData) y la agregues al catalogo.", this);
            return;
        }

        playerUpgrades.RegisterStartingWeapon(definition);
    }

    private void HandleAcquired(UpgradeDefinition definition)
    {
        if (weaponController == null) return;

        WeaponDefinition weapon = definition as WeaponDefinition;
        if (weapon == null || weapon.WeaponData == null) return;

        if (weaponController.currentWeapon != weapon.WeaponData)
            weaponController.EquipWeapon(weapon.WeaponData);
    }
}
