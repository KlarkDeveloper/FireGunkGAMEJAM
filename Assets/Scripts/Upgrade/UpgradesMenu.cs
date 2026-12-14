using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UpgradesMenu : MonoBehaviour
{
    public GameObject menuUpgradeObject;
    private void Awake()
    {
        menuUpgradeObject.SetActive(false);
    }

    public void OpenMenu()
    {
        menuUpgradeObject.SetActive(true);
    }

    public void CloseMenu()
    {
        menuUpgradeObject.SetActive(false);
    }
}
